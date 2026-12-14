# Stage only the Unity bootstrap files in a private, disposable workspace.
param(
    [string] $GameData = $(if ($env:DEADFIRE_DATA) { $env:DEADFIRE_DATA } else { 'E:\Programas\Steam\steamapps\common\Pillars of Eternity II\PillarsOfEternityII_Data' }),
    [string] $Loader = (Join-Path $PSScriptRoot '..\..\inspection\bepinex'),
    [string] $ReferenceSaves = ''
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
@($GameData,(Join-Path $repo 'build\The New Class Project'),(Join-Path $repo 'build\The New Class Project - Level Cap 33'),$ReferenceSaves) | Set-Content -LiteralPath (Join-Path $stage tncp-test.txt) -Encoding utf8
Copy-Item -LiteralPath (Join-Path $repo 'build\runtime\BepInEx\plugins\TNCP.AbilityTree\TNCP.AbilityTree.dll') -Destination $plugins -Force
$refs = @('Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.TextRenderingModule','Assembly-CSharp-firstpass','OEIFormats','OEICommon','Newtonsoft.Json') | ForEach-Object { "/reference:$managed\$_.dll" }
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library "/out:$plugins\UnityCheck.dll" "/reference:$stage\BepInEx\core\BepInEx.dll" @refs (Join-Path $PSScriptRoot 'UnityCheck.cs') (Join-Path $PSScriptRoot 'SettingsCheck.cs')
if ($LASTEXITCODE -ne 0) {throw 'Failed to compile UnityCheck'}
Write-Output "Prepared $stage"
