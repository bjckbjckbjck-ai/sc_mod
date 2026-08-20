$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$projectRoot = $PSScriptRoot
$gameRoot = Split-Path $projectRoot -Parent
$sourceProject = Join-Path $projectRoot 'tide-src\RisingTide.csproj'
$packageRoot = Join-Path $projectRoot 'package'
$outputDll = Join-Path $projectRoot 'tide-src\bin\Release\net9.0\FunSurvivalTide.dll'
$targetMod = Join-Path $gameRoot 'NetMods\bjck-oldman-FunSurvival-RisingTide-v2.00.netmod'
$temporaryZip = Join-Path $projectRoot 'bjck-oldman-rising-tide.zip'

dotnet build $sourceProject -c Release
if ($LASTEXITCODE -ne 0) {
    throw "RisingTide build failed with exit code $LASTEXITCODE. Package was not replaced."
}
Copy-Item -LiteralPath $outputDll -Destination (Join-Path $packageRoot 'FunSurvivalTide.dll') -Force

if ([IO.File]::Exists($temporaryZip)) {
    [IO.File]::Delete($temporaryZip)
}
[IO.Compression.ZipFile]::CreateFromDirectory($packageRoot, $temporaryZip, [IO.Compression.CompressionLevel]::Optimal, $false)
if ([IO.File]::Exists($targetMod)) {
    [IO.File]::Delete($targetMod)
}
[IO.File]::Move($temporaryZip, $targetMod)

Get-FileHash -Algorithm SHA256 -LiteralPath $targetMod
