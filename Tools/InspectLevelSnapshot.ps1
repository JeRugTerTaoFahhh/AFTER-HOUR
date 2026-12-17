param(
    [string]$ScenePath = 'Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity',
    [string]$ReportPath = 'Assets/_Game/Documentation/LevelSnapshotAudit.json'
)
$ErrorActionPreference = 'Stop'
$taskCulture = [Globalization.CultureInfo]::InvariantCulture
$taskHashBefore = (Get-FileHash -LiteralPath $ScenePath -Algorithm SHA256).Hash
$taskText = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $ScenePath))
$taskBlocks = [regex]::Matches($taskText, '(?ms)^--- !u!(\d+) &(-?\d+)[^\r\n]*\r?\n(.*?)(?=^--- !u!|\z)')
$taskNames = @{}; $taskTransforms = @{}; $taskTransformByObject = @{}; $taskBoxes = @(); $taskLights = @(); $taskLandingDoors = @()
function Read-Vector([string]$text, [string]$field) {
    $match = [regex]::Match($text, '(?m)^  ' + [regex]::Escape($field) + ': \{x: ([^,]+), y: ([^,]+), z: ([^,}]+)')
    if (-not $match.Success) { throw "Missing vector $field" }
    return @([double]::Parse($match.Groups[1].Value, $taskCulture), [double]::Parse($match.Groups[2].Value, $taskCulture), [double]::Parse($match.Groups[3].Value, $taskCulture))
}
function Read-Id([string]$text, [string]$field) { return [regex]::Match($text, '(?m)^  ' + $field + ': \{fileID: (-?\d+)').Groups[1].Value }
foreach ($taskBlock in $taskBlocks) {
    $taskKind = [int]$taskBlock.Groups[1].Value; $taskId = $taskBlock.Groups[2].Value; $taskBody = $taskBlock.Groups[3].Value
    switch ($taskKind) {
        1 { $taskNames[$taskId] = [regex]::Match($taskBody, '(?m)^  m_Name: (.*)').Groups[1].Value.Trim() }
        4 {
            if ($taskBody -notmatch '(?m)^  m_LocalPosition:') { continue }
            $taskObject = Read-Id $taskBody 'm_GameObject'
            $taskRotation = [regex]::Match($taskBody, '(?m)^  m_LocalRotation: (.*)').Groups[1].Value.Trim()
            $taskTransforms[$taskId] = @{ object = $taskObject; parent = (Read-Id $taskBody 'm_Father'); position = (Read-Vector $taskBody 'm_LocalPosition'); scale = (Read-Vector $taskBody 'm_LocalScale'); axisAligned = ($taskRotation -eq '{x: 0, y: 0, z: 0, w: 1}') }
            $taskTransformByObject[$taskObject] = $taskId
        }
        65 { $taskBoxes += @{ object = (Read-Id $taskBody 'm_GameObject'); size = (Read-Vector $taskBody 'm_Size'); center = (Read-Vector $taskBody 'm_Center'); enabled = ($taskBody -match '(?m)^  m_Enabled: 1'); trigger = ($taskBody -match '(?m)^  m_IsTrigger: 1') } }
        108 { $taskLights += @{ object = (Read-Id $taskBody 'm_GameObject'); enabled = ($taskBody -match '(?m)^  m_Enabled: 1') } }
        114 { if ($taskBody -match '(?m)^  landingFloor: ([2-5])') { $taskLandingDoors += @{ floor = [int]$Matches[1]; locked = ($taskBody -match '(?m)^  permanentlyLocked: 1'); key = [regex]::Match($taskBody, '(?m)^  requiredKey: (.*)').Groups[1].Value.Trim() } } }
    }
}
function World-Transform([string]$id) {
    $t = $taskTransforms[$id]
    if ($null -eq $t) { return @{ position = @(0.0,0.0,0.0); scale = @(1.0,1.0,1.0); axisAligned = $false } }
    if ($t.parent -eq '0') { return @{ position = $t.position; scale = $t.scale; axisAligned = $t.axisAligned } }
    $parent = World-Transform $t.parent
    $p = @(0.0,0.0,0.0); $s = @(0.0,0.0,0.0)
    for ($i=0; $i -lt 3; $i++) { $p[$i] = $parent.position[$i] + $t.position[$i] * $parent.scale[$i]; $s[$i] = $t.scale[$i] * $parent.scale[$i] }
    return @{ position = $p; scale = $s; axisAligned = ($t.axisAligned -and $parent.axisAligned) }
}
$taskBounds = @(); $taskSkipped = 0
foreach ($taskBox in $taskBoxes) {
    if (-not $taskBox.enabled -or $taskBox.trigger) { continue }
    $taskWorld = World-Transform $taskTransformByObject[$taskBox.object]
    if (-not $taskWorld.axisAligned) { $taskSkipped++; continue }
    $taskMin = @(0.0,0.0,0.0); $taskMax = @(0.0,0.0,0.0)
    for ($taskAxis=0; $taskAxis -lt 3; $taskAxis++) {
        $taskCenter = $taskWorld.position[$taskAxis] + $taskBox.center[$taskAxis] * $taskWorld.scale[$taskAxis]
        $taskHalf = [Math]::Abs($taskBox.size[$taskAxis] * $taskWorld.scale[$taskAxis]) * .5
        $taskMin[$taskAxis] = $taskCenter - $taskHalf; $taskMax[$taskAxis] = $taskCenter + $taskHalf
    }
    $taskBounds += @{ object = $taskBox.object; name = $taskNames[$taskBox.object]; min = $taskMin; max = $taskMax }
}
$taskSteps = @($taskBounds | Where-Object { $_.name -in @('Step up A','Step up B') })
$taskHeadroom = @()
foreach ($taskStep in $taskSteps) {
    $taskX = ($taskStep.min[0] + $taskStep.max[0]) * .5; $taskZ = ($taskStep.min[2] + $taskStep.max[2]) * .5
    $taskAbove = @($taskBounds | Where-Object { $_.object -ne $taskStep.object -and $_.min[0] -le $taskX -and $_.max[0] -ge $taskX -and $_.min[2] -le $taskZ -and $_.max[2] -ge $taskZ -and $_.min[1] -gt $taskStep.max[1] + .01 } | Sort-Object { $_.min[1] })
    if ($taskAbove.Count -gt 0) {
        $taskHit = $taskAbove[0]
        $taskHeadroom += @{ step = $taskStep.name; foot = @($taskX,$taskStep.max[1],$taskZ); clearance = [Math]::Round($taskHit.min[1] - $taskStep.max[1],4); obstruction = $taskHit.name; obstructionId = $taskHit.object }
    }
}
$taskFixtures = @($taskLights | Where-Object { $taskNames[$_.object] -eq 'Fluorescent light' -or $taskNames[$_.object] -like 'Landing light F*' })
$taskSouthWall = $taskBounds | Where-Object name -EQ 'Stairwell south wall' | Select-Object -First 1
$taskHalfLandingSeams = @()
$taskSlabOverlaps = @()
foreach ($taskLobby in @($taskBounds | Where-Object { $_.name -in @('Stair lobby floor','Stair lobby ceiling') })) {
    foreach ($taskOffice in @($taskBounds | Where-Object { $_.name -in @('Office platform','Office ceiling') })) {
        $taskOverlapX = [Math]::Min($taskLobby.max[0],$taskOffice.max[0]) - [Math]::Max($taskLobby.min[0],$taskOffice.min[0])
        $taskOverlapZ = [Math]::Min($taskLobby.max[2],$taskOffice.max[2]) - [Math]::Max($taskLobby.min[2],$taskOffice.min[2])
        $taskOverlapY = [Math]::Min($taskLobby.max[1],$taskOffice.max[1]) - [Math]::Max($taskLobby.min[1],$taskOffice.min[1])
        if ($taskOverlapX -gt .01 -and $taskOverlapY -gt .01 -and $taskOverlapZ -gt .01) {
            $taskSlabOverlaps += @{ lobby = $taskLobby.name; office = $taskOffice.name; top = [Math]::Round($taskLobby.max[1],3); overlapArea = [Math]::Round($taskOverlapX*$taskOverlapZ,3) }
        }
    }
}
if ($null -ne $taskSouthWall) {
    $taskHalfLandingSeams = @($taskBounds | Where-Object name -EQ 'Half landing' | ForEach-Object {
        @{ landingTop = [Math]::Round($_.max[1],3); gapMetres = [Math]::Round($_.min[2] - $taskSouthWall.max[2],4) }
    })
}
$taskHashAfter = (Get-FileHash -LiteralPath $ScenePath -Algorithm SHA256).Hash
if ($taskHashBefore -ne $taskHashAfter) { throw 'Scene changed during inspection; rerun against a stable snapshot.' }
$taskReport = [ordered]@{
    scene = $ScenePath; timeUtc = [DateTime]::UtcNow.ToString('o'); sha256 = $taskHashAfter
    mode = 'Read-only serialized snapshot. Axis-aligned BoxColliders only; does not replace Physics/Play Mode validation.'
    sceneModifiedByInspector = $false; axisAlignedBoxes = $taskBounds.Count; rotatedBoxesNotEvaluated = $taskSkipped
    stairSteps = $taskSteps.Count
    stepThicknessMin = ($taskSteps | ForEach-Object { $_.max[1] - $_.min[1] } | Measure-Object -Minimum).Minimum
    stepThicknessMax = ($taskSteps | ForEach-Object { $_.max[1] - $_.min[1] } | Measure-Object -Maximum).Maximum
    minimumMeasuredCenterHeadroom = ($taskHeadroom | Measure-Object -Property clearance -Minimum).Minimum
    headroomBelow2_1 = @($taskHeadroom | Where-Object { $_.clearance -lt 2.1 })
    ceilingFixtures = $taskFixtures.Count; enabledCeilingFixtures = @($taskFixtures | Where-Object enabled).Count
    halfLandingSouthWallSeams = $taskHalfLandingSeams
    coplanarLobbyOfficeOverlaps = $taskSlabOverlaps
    landingDoors = $taskLandingDoors
    notes = @('Measures saved scene, not a pending Editor repair.', 'Ray center sampling cannot certify full capsule clearance, wall seams, MeshColliders or NavMesh.', 'Use AFTER HOURS > Level Repair > 1, then 2, then 3 for the actual in-place scene repair and physics validation.')
}
$taskReport | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $ReportPath -Encoding utf8
Write-Output ("READ-ONLY: {0} stair steps; center headroom min {1:N3}m; {2}/{3} ceiling fixtures enabled; {4} obstruction samples below 2.1m." -f $taskSteps.Count, $taskReport.minimumMeasuredCenterHeadroom, $taskReport.enabledCeilingFixtures, $taskFixtures.Count, $taskReport.headroomBelow2_1.Count)
