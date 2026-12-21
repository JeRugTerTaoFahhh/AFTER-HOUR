# Builds the game with BuildCheck in it, lets it play itself in a small window (about two minutes) and reports: Logs/Build/BuildCheck.txt and
# pictures. The Editor cannot show what only goes wrong in a built game. The player's save and settings are put back. Unity must be closed.
param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; Set-Location $root
if (-not $SkipBuild) {
    if (Get-Process Unity -ErrorAction SilentlyContinue) { 'Unity is open: close it first.'; exit 1 }
    $r = Start-Process 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -ArgumentList "-batchmode -projectPath `"$root`" -executeMethod AfterHours.Editor.ReleaseBuild.CheckBatch -logFile Logs/CheckBuild.log" -PassThru; $null = $r.Handle; $r.WaitForExit()
    if ($r.ExitCode -ne 0) { "BUILD FAILED, see Logs/CheckBuild.log"; Select-String Logs/CheckBuild.log -Pattern 'error CS' | Select-Object -First 10 | ForEach-Object Line; exit 1 }
}
$out = "$root\Logs\Build"; New-Item -ItemType Directory -Force $out | Out-Null; Get-ChildItem $out -File | Remove-Item
$save = "$env:USERPROFILE\AppData\LocalLow\Chatchawal Labkim\AFTER HOURS\afterhours-checkpoint-v1.json"; $kept = "$out\save.bak"; $had = Test-Path $save; if ($had) { Copy-Item $save $kept }
$key = 'HKCU\Software\Chatchawal Labkim\AFTER HOURS'; $hadKey = Test-Path "Registry::$key"; if ($hadKey) { reg export $key "$out\settings.reg" /y | Out-Null }
try {
    $p = Start-Process "$root\Builds\Check\AfterHours.exe" -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile `"$out\Player.log`" -selfcheck `"$out`"" -PassThru; $null = $p.Handle
    if (-not $p.WaitForExit(270000)) { Stop-Process -Id $p.Id -Force; 'TIMEOUT' }
} finally {
    if ($had) { Copy-Item $kept $save -Force } elseif (Test-Path $save) { Remove-Item $save }
    if (Test-Path "Registry::$key") { Remove-Item "Registry::$key" -Recurse }; if ($hadKey) { reg import "$out\settings.reg" 2>$null }
}
Get-Content "$out\BuildCheck.txt"; if (Select-String "$out\BuildCheck.txt" -Pattern 'BUILD CHECK PASS' -Quiet) { exit 0 } else { exit 1 }
