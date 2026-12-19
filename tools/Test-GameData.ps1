# Use a fresh PowerShell 7 process so the installed managed assemblies are released on exit.
param(
    [string] $GameData = $(if ($env:DEADFIRE_DATA) { $env:DEADFIRE_DATA } else { 'E:\Programas\Steam\steamapps\common\Pillars of Eternity II\PillarsOfEternityII_Data' })
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$assembly = Join-Path $GameData 'Managed\Assembly-CSharp.dll'
[void][Reflection.Assembly]::LoadFrom($assembly)
$results = [ordered]@{
    FileVersion = (Get-Item -LiteralPath (Join-Path $GameData '..\PillarsOfEternityII.exe')).VersionInfo.ProductVersion
    AssemblySHA256 = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
    Profiles = @()
    Errors = @()
}
foreach ($profile in @('The New Class Project','Workshop')) {
    $folder = Join-Path $root "build\$profile"
    $files = @(Get-ChildItem -LiteralPath $folder -File -Recurse -Filter '*.gamedatabundle')
    if ($files.Count -eq 0) { throw "No GameData in $profile" }
    $files += Get-Item -LiteralPath (Join-Path $folder 'general\tncp_level_33.json')
    $total = 0
    foreach ($file in $files) {
        try {
            $expected = (Get-Content -Raw -LiteralPath $file.FullName -Encoding utf8 | ConvertFrom-Json -AsHashtable -Depth 100).GameDataObjects
            $loaded = [Game.GameData.GameDataBundle]::LoadJson($file.FullName)
            if ($loaded.DataObjects.Count -ne $expected.Count) { throw "Loaded $($loaded.DataObjects.Count) of $($expected.Count)" }
            for ($i = 0; $i -lt $expected.Count; $i++) {
                $obj = $loaded.DataObjects[$i]
                if ($obj.ID -ne [guid]$expected[$i].ID -or $obj.Components.Count -ne $expected[$i].Components.Count) {
                    throw "Object or component mismatch for $($expected[$i].DebugName)"
                }
            }
            $total += $loaded.DataObjects.Count
        }
        catch {
            $ex = $_.Exception.GetBaseException()
            $results.Errors += "$profile / $($file.Name) / $($ex.Message)"
        }
    }
    $results.Profiles += [ordered]@{ Profile = $profile; Files = $files.Count; Objects = $total }
}
$results | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $root 'reports\managed.json') -Encoding utf8
$results.Profiles | ForEach-Object { [pscustomobject]$_ } | Format-Table
if ($results.Errors.Count) {
    $results.Errors | Select-Object -First 15
    throw "$($results.Errors.Count) managed parser failures"
}
