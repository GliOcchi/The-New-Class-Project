# Run in a fresh PowerShell 7 process after Build.ps1. No Unity window is opened.
param(
    [string] $GameData = $(if ($env:DEADFIRE_DATA) { $env:DEADFIRE_DATA } else { 'E:\Programas\Steam\steamapps\common\Pillars of Eternity II\PillarsOfEternityII_Data' })
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$plugin = Join-Path $root 'build\runtime\BepInEx\plugins\TNCP.AbilityTree\TNCP.AbilityTree.dll'
$game = [Reflection.Assembly]::LoadFrom((Join-Path $GameData 'Managed\Assembly-CSharp.dll'))
$getter = $game.GetType('Game.UI.UICharacterAbilityTreeGetter', $true)
$reload = $getter.GetMethod('ReloadTrees', [Reflection.BindingFlags]'Instance, NonPublic')
if (!$reload -or $reload.GetParameters().Length -or $reload.ReturnType -ne [void] -or
    $getter.GetField('ParentTable').FieldType.Name -ne 'UITable') {
    throw 'Incompatible ability tree hooks'
}
$assembly = [Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($plugin))
$fit = $assembly.GetType('TNCP.Layout', $true).GetMethod('FitRatio', [Reflection.BindingFlags]'NonPublic,Static')
$samples = foreach ($width in @(1546.3, 1276.8)) {
    # Synthetic rows. Actual subclasses, branches and conditional visibility
    # change the width. The plugin measures the live clones after layout.
    foreach ($columns in @(1, 12, 20, 21, 31, 42, 60)) {
        $right = [single]($columns * 75 - 5)
        $factor = $fit.Invoke($null, @([single]$width, $right))
        if ($factor -le 0 -or $factor -gt 1 -or $factor * $right -gt $width - 13.99 -or
            ($right -le $width - 14 -and $factor -ne 1)) {
            throw "Unexpected fit for $columns columns in $width units"
        }
        [ordered]@{ Width = $width; Columns = $columns; UnscaledRight = $right; Ratio = $factor }
    }
}
$report = [ordered]@{
    Test = 'Managed signatures and synthetic width calculation only'
    GameSHA256 = (Get-FileHash -LiteralPath $game.Location).Hash
    PluginSHA256 = (Get-FileHash -LiteralPath $plugin).Hash
    References = @($assembly.GetReferencedAssemblies() | ForEach-Object FullName)
    Samples = @($samples)
}
[void][System.IO.Directory]::CreateDirectory((Join-Path $root 'reports'))
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $root 'reports\layout.json') -Encoding utf8
Write-Output "Verified ReloadTrees signature and $($samples.Count) synthetic row widths."
