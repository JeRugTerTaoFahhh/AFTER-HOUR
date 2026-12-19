# Regenerates the AFTER HOURS map end to end, stopping at the first failure.
#   Blender props -> Stage1Campaign -> Stage2Environment -> UniversityWalkCheck -> Stage3Promote
# Usage:  powershell -ExecutionPolicy Bypass -File Tools\Regenerate.ps1 [-SkipBlender] [-NoPromote] [-DryRun]
# Unity must be closed: this script never closes it for you.
param([switch]$SkipBlender, [switch]$NoPromote, [switch]$DryRun)
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $Root
$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe'
$Blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
$Stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$LayoutLog = 'ArtSource/UniversityPass/LayoutV2.txt'
$WalkLog = 'ArtSource/UniversityPass/PlayWalk.txt'
New-Item -ItemType Directory -Force 'Logs' | Out-Null

function Stop-Regen([string]$Why) { Write-Output "REGENERATE FAIL: $Why"; exit 1 }

function Invoke-Tool([string]$Name, [string]$Exe, [string]$ArgLine, [string]$OutLog) {
    Write-Host "== $Name"
    if ($DryRun) { Write-Host "   `"$Exe`" $ArgLine"; return 0 }
    $started = Get-Date
    if ($OutLog) {
        $p = Start-Process -FilePath $Exe -ArgumentList $ArgLine -PassThru -Wait -NoNewWindow -RedirectStandardOutput $OutLog
    } else {
        $p = Start-Process -FilePath $Exe -ArgumentList $ArgLine -PassThru -Wait
    }
    Write-Host ("   exit {0} after {1:n1} min" -f $p.ExitCode, ((Get-Date) - $started).TotalMinutes)
    return $p.ExitCode
}

function Invoke-Unity([string]$Name, [string]$Method, [switch]$NoQuit) {
    $quit = if ($NoQuit) { '' } else { '-quit ' }
    $log = "Logs/Regen_${Stamp}_$Name.log"
    $line = "-batchmode $quit-projectPath `"$Root`" -executeMethod $Method -logFile `"$log`""
    $code = Invoke-Tool $Name $Unity $line $null
    if (-not $DryRun -and $code -ne 0) { Stop-Regen "$Name exited $code (see $log)" }
}

# Guards
# Only the Editor locks the project; Unity's MCP helper is also called unity.exe but lives under AppData\Local\Unity\bin.
$Editors = @(Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { -not $_.Path -or $_.Path -notlike '*\AppData\Local\Unity\bin\*' })
if ($Editors.Count -gt 0) {
    if ($DryRun) { Write-Output 'WARNING: Unity is open; a real run would stop here.' }
    else { Stop-Regen 'Unity is open. Ask the owner to close the Unity Editor (never close it yourself).' }
}
if (Test-Path 'Library/UniversityWalkCheckpoint.bak') {
    Stop-Regen 'Library/UniversityWalkCheckpoint.bak exists from an interrupted walk; restore the checkpoint save first (see CLAUDE.md).'
}

# 1 Blender props
if (-not $SkipBlender) {
    $blog = "Logs/Regen_${Stamp}_Blender.log"
    $code = Invoke-Tool 'Blender' $Blender '-b --factory-startup --python ArtSource/Blender/build_props.py' $blog
    if (-not $DryRun) {
        $done = Select-String -Path $blog -Pattern '^DONE \d+' | Select-Object -Last 1
        if ($code -ne 0 -or -not $done) { Stop-Regen "Blender props failed (see $blog)" }
        Write-Output "   $($done.Line)"
    }
}

# 2 Campaign scene
Invoke-Unity 'Stage1' 'AfterHours.Editor.CampaignLayoutRebuild.Stage1Campaign'
if (-not $DryRun) {
    $v = Select-String -Path $LayoutLog -Pattern 'Validation errors: (\d+)' | Select-Object -Last 1
    if (-not $v -or $v.Matches[0].Groups[1].Value -ne '0') { Stop-Regen "Stage1 validation not clean (see $LayoutLog)" }
    Write-Output '   Validation errors: 0'
}

# 3 Environment pass
Invoke-Unity 'Stage2' 'AfterHours.Editor.CampaignLayoutRebuild.Stage2Environment'

# 4 Full play-through (no -quit: the check exits Unity itself)
$walkStart = Get-Date
Invoke-Unity 'Walk' 'UniversityWalkCheck.Batch' -NoQuit
if (-not $DryRun) {
    $fresh = (Test-Path $WalkLog) -and ((Get-Item $WalkLog).LastWriteTime -gt $walkStart)
    if (-not $fresh -or -not (Select-String -Path $WalkLog -Pattern 'CREDITS PASS' -Quiet)) {
        Stop-Regen "walk did not reach CREDITS PASS; last steps: $((Get-Content $WalkLog -Tail 3) -join ' | ')"
    }
    Write-Output '   CREDITS PASS'
}

# 5 Promote
if ($NoPromote) { Write-Output '== Promote skipped (-NoPromote)' }
else { Invoke-Unity 'Promote' 'AfterHours.Editor.CampaignLayoutRebuild.Stage3Promote' }

Write-Output $(if ($DryRun) { 'DRY RUN OK' } else { 'REGENERATE PASS' })
