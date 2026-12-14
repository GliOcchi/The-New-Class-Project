# Compile against the installed Mono game and the verified Windows x64 loader.
param(
    [string] $GameData = $(if ($env:DEADFIRE_DATA) { $env:DEADFIRE_DATA } else { 'E:\Programas\Steam\steamapps\common\Pillars of Eternity II\PillarsOfEternityII_Data' }),
    [string] $Core = (Join-Path $PSScriptRoot '..\..\inspection\bepinex\BepInEx\core')
)
$ErrorActionPreference = 'Stop'
$sdk = @(dotnet --list-sdks | Where-Object { $_ -match '^\d+\.\d+\.\d+ ' })[-1]
if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'Install .NET SDK 8 or later.' }
$compiler = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$references = foreach ($name in @('mscorlib', 'System', 'System.Core', 'UnityEngine', 'UnityEngine.CoreModule',
        'UnityEngine.UI', 'UnityEngine.PhysicsModule', 'UnityEngine.TextRenderingModule', 'UnityEngine.UIModule',
        'Assembly-CSharp', 'Assembly-CSharp-firstpass', 'OEICommon', 'OEIFormats', 'Newtonsoft.Json')) {
    '-reference:' + (Resolve-Path -LiteralPath (Join-Path $GameData "Managed\$name.dll")).Path
}
$expected = @{
    'BepInEx.dll'  = '780F175821781C14FDC349BF214603B7BAB594AC556AECB1F6679B80248133F0'
    '0Harmony.dll' = '1A21CC03424FC82C3DD1346905D16494536B9595AE4162228D99FB7C285C1031'
}
foreach ($file in $expected.Keys | Sort-Object) {
    $path = Join-Path $Core $file
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected[$file]) {
        throw "Use the official BepInEx 5.4.23.6 Windows x64 distribution for $file"
    }
    $references += '-reference:' + $path
}
$out = Join-Path $PSScriptRoot '..\build\runtime\BepInEx\plugins\TNCP.AbilityTree'
[void][System.IO.Directory]::CreateDirectory($out)
$dll = Join-Path $out 'TNCP.AbilityTree.dll'
$sources = 'AbilityTree.cs','Settings.cs','OptionsMenu.cs','SaveLevels.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
dotnet $compiler -noconfig -nostdlib -nologo -target:library -optimize+ -deterministic+ -warnaserror+ "-out:$dll" @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Ability tree compilation failed.' }
Get-FileHash -LiteralPath $dll -Algorithm SHA256
