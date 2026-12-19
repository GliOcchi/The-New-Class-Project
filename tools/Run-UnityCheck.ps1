# Each pass starts a new private player. Only the settings file crosses restarts.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$stage=Join-Path $root 'build\UnityCheck'
$exe=Join-Path $stage 'PillarsOfEternityII.exe'
foreach ($file in @('tncp-test.txt','BepInEx\plugins\UnityCheck.dll','BepInEx\patchers\OfflineProfile.dll')) {
    if (!(Test-Path -LiteralPath (Join-Path $stage $file))) { throw "Missing probe file $file" }
}
$suffix = if ((Split-Path -Leaf (Get-Content -LiteralPath "$stage\tncp-test.txt")[1]) -eq 'Workshop') {'-workshop'} else {''}
$stamp=(Get-FileHash -LiteralPath "$stage\BepInEx\plugins\TNCP.AbilityTree.dll").Hash.ToLowerInvariant()
$report=@("Plugin SHA256 $stamp")
$loader=@()
foreach ($pass in @('first','level20','level33')) {
    $argsList=@('-batchmode','-nographics','-silent-crashes','-tncp-isolated-check',"-tncp-$pass",'-logFile','UnityCheck.log')
    $test=Start-Process -FilePath $exe -WorkingDirectory $stage -ArgumentList $argsList -WindowStyle Hidden -PassThru
    $start=$test.StartTime
    for ($i=0; $i -lt 400 -and !$test.HasExited; $i++) {
        Start-Sleep -Milliseconds 300
        $result=Get-Item -LiteralPath "$stage\result.txt" -ErrorAction SilentlyContinue
        if ($result -and $result.LastWriteTime -ge $start -and
            ((Get-Content -LiteralPath $result.FullName -Tail 1) -cin @('PASS','FAIL'))) {break}
    }
    # Only the disposable instance can hang at Unity shutdown after Environment.Exit.
    if (!$test.WaitForExit(2500) -and $test.Path -eq $exe) {
        Stop-Process -InputObject $test -Force
        if (!$test.WaitForExit(5000)) {throw 'Test process did not stop'}
    }
    $result=Get-Item -LiteralPath "$stage\result.txt"
    if ($result.LastWriteTime -lt $start) {throw 'No fresh test report'}
    $lines=Get-Content -LiteralPath $result.FullName
    if ($lines[-1] -cne 'PASS') {
        $lines | Select-Object -Last 10
        throw "Probe failed or incomplete on $pass"
    }
    $log=Get-Content -LiteralPath "$stage\BepInEx\LogOutput.log"
    if ($log -match '\[(Error|Fatal)\s*:') {throw "Check the BepInEx log for $pass"}
    $lines | Select-String 'Single installed|Integrated cap|Native Options|^PASS$'
    $report+=@("Run $pass")+$lines
    $loader+=@("Run $pass")+@($log | Where-Object {$_ -match 'Ability Tree|TNCP local validation|BepInEx 5'})
}
$report | Set-Content -LiteralPath "$root\reports\unity$suffix.txt" -Encoding utf8
$loader | Set-Content -LiteralPath "$root\reports\loader$suffix.txt" -Encoding utf8
