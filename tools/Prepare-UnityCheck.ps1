# Stage only the Unity bootstrap files in a private, disposable workspace.
param(
    [string] $GameData = $(if ($env:DEADFIRE_DATA) { $env:DEADFIRE_DATA } else { 'E:\Programas\Steam\steamapps\common\Pillars of Eternity II\PillarsOfEternityII_Data' }),
    [string] $Loader = (Join-Path $PSScriptRoot '..\..\inspection\bepinex'),
    [string] $ReferenceSaves = '',
    [switch] $Workshop,
    [switch] $Installed
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$game = Split-Path -Parent $GameData
$stage = Join-Path $repo 'build\UnityCheck'
$data = Join-Path $stage 'PillarsOfEternityII_Data'
$managed = Join-Path $data Managed
$plugins = Join-Path $stage 'BepInEx\plugins'
if ((Test-Path -LiteralPath $stage) -and !(Test-Path -LiteralPath (Join-Path $stage 'tncp-test.txt'))) {
    throw 'Refusing to reuse an unmarked player directory.'
}
if (!(Test-Path -LiteralPath $stage)) {
    [void](New-Item -ItemType Directory -Path $data -Force)
    foreach ($file in @('PillarsOfEternityII.exe','UnityPlayer.dll','MonoBleedingEdge','steam_api64.dll','SteamworksNative.dll')) {
        Copy-Item -LiteralPath (Join-Path $game $file) -Destination $stage -Recurse
    }
    foreach ($file in @('app.info','boot.config','globalgamemanagers','globalgamemanagers.assets','level0','sharedassets0.assets','sharedassets0.assets.resS','sharedassets0.resource','resources.assets','resources.assets.resS','Managed','Resources','Plugins')) {
        Copy-Item -LiteralPath (Join-Path $GameData $file) -Destination $data -Recurse
    }
    foreach ($file in @('winhttp.dll','doorstop_config.ini','BepInEx')) {
        Copy-Item -LiteralPath (Join-Path $Loader $file) -Destination $stage -Recurse
    }
    [void](New-Item -ItemType Directory -Path $plugins -Force)
}
if ($Workshop -and $Installed) {throw 'Select one core profile'}
$core = if ($Workshop) {'Workshop'} else {'The New Class Project'}
$source = if ($Installed) {Join-Path $GameData "override\$core"} else {Join-Path $repo "build\$core"}
$runtime = if ($Installed) {$game} else {Join-Path $repo 'build\runtime'}
$overrides = Join-Path $data 'override'
$copy = Join-Path $overrides $core
if (!(Test-Path -LiteralPath "$source\general\tncp_level_33.json")) {throw "Missing cap data in $source"}
# Use native mod discovery on a clean directory. Keep previous fixtures out
# of the scan, even when switching from the manual profile to Workshop icons.
[void][IO.Directory]::CreateDirectory($overrides)
foreach ($path in @($stage,$data,$overrides)) {
    if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw "Linked path $path"}
}
foreach ($previous in Get-ChildItem -LiteralPath $overrides -Directory -Force) {
    if ($previous.Name -notin @('The New Class Project','Workshop') -or
        $previous.Attributes -band [IO.FileAttributes]::ReparsePoint -or
        !(Test-Path -LiteralPath (Join-Path $previous.FullName 'general\tncp_level_33.json'))) {throw 'Unexpected test override'}
    $prior=Join-Path $stage ('previous-core-'+[guid]::NewGuid().ToString('N'))
    if ($previous.Parent.FullName -ne $overrides -or (Split-Path -Parent $prior) -ne $stage) {throw 'Unexpected fixture location'}
    Move-Item -LiteralPath $previous.FullName -Destination $prior
}
Copy-Item -LiteralPath $source -Destination $copy -Recurse
@($GameData,$copy,$ReferenceSaves) | Set-Content -LiteralPath (Join-Path $stage tncp-test.txt) -Encoding utf8
Copy-Item -LiteralPath (Join-Path $runtime 'BepInEx\plugins\TNCP.AbilityTree\TNCP.AbilityTree.dll') -Destination $plugins -Force
if ($Installed) {
    [void][IO.Directory]::CreateDirectory("$stage\BepInEx\config")
    Copy-Item -LiteralPath "$game\BepInEx\config\gliocchi.tncp.abilitytree.cfg" -Destination "$stage\BepInEx\config" -Force
}
$refs = @('Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.TextRenderingModule','Assembly-CSharp-firstpass','OEIFormats','OEICommon','Newtonsoft.Json') | ForEach-Object { "/reference:$managed\$_.dll" }
$compiler = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$patchers = Join-Path $stage 'BepInEx\patchers'
[void][System.IO.Directory]::CreateDirectory($patchers)
& $compiler /nologo /target:library "/out:$patchers\OfflineProfile.dll" "/reference:$stage\BepInEx\core\Mono.Cecil.dll" (Join-Path $PSScriptRoot 'OfflineProfile.cs')
if ($LASTEXITCODE -ne 0) {throw 'Failed to compile profile isolation'}
& $compiler /nologo /target:library "/out:$plugins\UnityCheck.dll" "/reference:$stage\BepInEx\core\BepInEx.dll" @refs (Join-Path $PSScriptRoot 'UnityCheck.cs') (Join-Path $PSScriptRoot 'SettingsCheck.cs') (Join-Path $PSScriptRoot 'OfflineCheck.cs')
if ($LASTEXITCODE -ne 0) {throw 'Failed to compile UnityCheck'}
Write-Output "Prepared $stage"
