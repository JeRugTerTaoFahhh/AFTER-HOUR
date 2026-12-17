param()
$ErrorActionPreference = 'Stop'
$taskProjectRoot = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $taskProjectRoot
try {
    [xml]$taskRuntimeProject = Get-Content -LiteralPath 'Assembly-CSharp.csproj'
    $taskEngineReference = $taskRuntimeProject.SelectNodes('//Reference/HintPath') | Where-Object { $_.InnerText -like '*Managed\UnityEngine\UnityEngine.dll' } | Select-Object -First 1
    if ($null -eq $taskEngineReference) { throw 'Generate project files in Unity before compiling.' }
    $taskDataDirectory = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $taskEngineReference.InnerText))
    $taskCompiler = Get-ChildItem -LiteralPath (Join-Path $taskDataDirectory 'DotNetSdk/sdk') -Recurse -Filter csc.dll | Select-Object -First 1 -ExpandProperty FullName
    if (-not $taskCompiler) { throw 'The Unity installation does not contain the C# compiler.' }
    $taskOutputDirectory = Join-Path $taskProjectRoot 'Temp/CampaignCompile'
    New-Item -ItemType Directory -Force $taskOutputDirectory | Out-Null
    foreach ($taskKind in @('Runtime', 'Editor')) {
        $taskProjectName = if ($taskKind -eq 'Runtime') { 'Assembly-CSharp.csproj' } else { 'Assembly-CSharp-Editor.csproj' }
        [xml]$taskProject = Get-Content -LiteralPath $taskProjectName
        $taskReferences = @($taskProject.SelectNodes('//Reference/HintPath') | ForEach-Object {
            if (Test-Path -LiteralPath $_.InnerText) { '/reference:"' + (Resolve-Path -LiteralPath $_.InnerText).Path + '"' }
        })
        $taskSources = @(Get-ChildItem -LiteralPath 'Assets/_Game/Scripts' -Recurse -Filter *.cs | Where-Object {
            if ($taskKind -eq 'Editor') { $_.FullName -match '\\Editor\\' } else { $_.FullName -notmatch '\\Editor\\' }
        } | ForEach-Object { '"' + $_.FullName + '"' })
        $taskAssemblyName = if ($taskKind -eq 'Runtime') { 'Assembly-CSharp.dll' } else { 'Assembly-CSharp-Editor.dll' }
        $taskArguments = @('/nologo', '/nostdlib+', '/target:library', '/langversion:9.0', '/warnaserror+', ('/out:"' + (Join-Path $taskOutputDirectory $taskAssemblyName) + '"'))
        if ($taskKind -eq 'Editor') {
            $taskArguments += '/define:UNITY_EDITOR'
            $taskArguments += '/reference:"' + (Join-Path $taskOutputDirectory 'Assembly-CSharp.dll') + '"'
        }
        $taskResponseFile = Join-Path $taskOutputDirectory ($taskKind + '.rsp')
        ($taskArguments + $taskReferences + $taskSources) | Set-Content -LiteralPath $taskResponseFile -Encoding utf8
        & dotnet $taskCompiler "/noconfig" "@$taskResponseFile"
        if ($LASTEXITCODE -ne 0) { throw "$taskKind compilation failed." }
        Write-Output "PASS: $taskKind ($($taskSources.Count) source files, warnings treated as errors)."
    }
} finally {
    Pop-Location
}
