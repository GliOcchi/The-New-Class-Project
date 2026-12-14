# Run the test copy only. The data probe is complete before any campaign starts.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$stage=Join-Path $root 'build\UnityCheck'
$exe=Join-Path $stage 'PillarsOfEternityII.exe'
if (!(Test-Path -LiteralPath "$stage\tncp-test.txt") -or !(Test-Path -LiteralPath "$stage\BepInEx\plugins\UnityCheck.dll")) {throw 'Test harness not staged'}
$test=Start-Process -FilePath $exe -WorkingDirectory $stage -ArgumentList '-batchmode','-nographics','-silent-crashes','-tncp-isolated-check','-logFile','UnityCheck.log' -WindowStyle Hidden -PassThru
$start=$test.StartTime
for ($i=0; $i -lt 180 -and !$test.HasExited; $i++) {
    Start-Sleep -Milliseconds 300
    $result=Get-Item -LiteralPath "$stage\result.txt" -ErrorAction SilentlyContinue
    if ($result -and $result.LastWriteTime -ge $start -and ((Get-Content -LiteralPath $result.FullName -Raw) -match 'PASS|Exception:')) {break}
}
# The Unity bootstrap can wait on its own shutdown after Environment.Exit.
# Dispose only the player instance started above and only in this workspace.
if (!$test.WaitForExit(2500) -and $test.Path -eq $exe) {
    Stop-Process -InputObject $test -Force
    [void]$test.WaitForExit(5000)
    Write-Output 'Stopped isolated player after probe or timeout.'
}
$result=Get-Item -LiteralPath "$stage\result.txt"
if ($result.LastWriteTime -lt $start) {throw 'No fresh test report'}
Get-Content -LiteralPath $result.FullName -Tail 6
if ((Get-Content -LiteralPath $result.FullName -Tail 1) -ne 'PASS') {throw 'Probe failed'}
$stamp=(Get-FileHash -LiteralPath "$stage\BepInEx\plugins\TNCP.AbilityTree.dll").Hash.ToLowerInvariant()
@("Plugin SHA256 $stamp") + (Get-Content -LiteralPath $result.FullName) | Set-Content -LiteralPath "$root\reports\unity.txt" -Encoding utf8
Get-Content -LiteralPath "$stage\BepInEx\LogOutput.log" | Select-String 'Ability Tree|TNCP local validation|BepInEx 5' | ForEach-Object { $_.Line } | Set-Content -LiteralPath "$root\reports\loader.txt" -Encoding utf8
