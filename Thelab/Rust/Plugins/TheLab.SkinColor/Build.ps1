[CmdletBinding()]
param(
    [string]$RefsDir = (Join-Path $PSScriptRoot 'references'),
    [string]$HarmonyDir = (Join-Path $RefsDir 'Libraries'),
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $PSScriptRoot 'bin\Release'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$references = @(
    'Rocket\Rocket.API.dll', 'Rocket\Rocket.Core.dll',
    'Managed\Assembly-CSharp.dll', 'Managed\UnityEngine.dll',
    'Managed\UnityEngine.CoreModule.dll', 'Managed\com.rlabrecque.steamworks.net.dll',
    'Managed\SDG.NetTransport.dll', 'Managed\Newtonsoft.Json.dll', 'Managed\UnturnedDat.dll'
) | ForEach-Object { (Resolve-Path -LiteralPath (Join-Path $RefsDir $_)).Path }
$references += (Resolve-Path -LiteralPath (Join-Path $HarmonyDir '0Harmony.dll')).Path
$options = @('/nologo', '/optimize+', '/warn:4', '/noconfig', '/nostdlib+', '/utf8output')
$options += @('mscorlib', 'netstandard', 'System', 'System.Core', 'System.Xml', 'System.Xml.Linq') |
    ForEach-Object { "/r:$RefsDir\Managed\$_.dll" }
$options += $references | ForEach-Object { "/r:$_" }
$sources = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File).FullName
& $compiler @options '/target:library' "/resource:$PSScriptRoot\TheLab.SkinColor.xml,TheLab.SkinColor.xml" "/out:$out\TheLab.SkinColor.dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }
Write-Output "Built $out\TheLab.SkinColor.dll"
if ($Test) {
    $testDir = Join-Path $PSScriptRoot 'bin\Tests'
    New-Item -ItemType Directory -Force -Path $testDir | Out-Null
    Copy-Item -LiteralPath $references -Destination $testDir -Force
    foreach ($extra in 'netstandard', 'SDG.NetPak.Runtime', 'SystemEx', 'UnityEngine.PhysicsModule', 'SDG.Glazier.Runtime') {
        $file = Join-Path $RefsDir "Managed\$extra.dll"
        if (Test-Path -LiteralPath $file) { Copy-Item -LiteralPath $file -Destination $testDir -Force }
    }
    Copy-Item -LiteralPath "$out\TheLab.SkinColor.dll" -Destination $testDir -Force
    & $compiler @options '/target:exe' "/out:$testDir\Tests.exe" "/r:$out\TheLab.SkinColor.dll" "$PSScriptRoot\Tests\Tests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & "$testDir\Tests.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}
