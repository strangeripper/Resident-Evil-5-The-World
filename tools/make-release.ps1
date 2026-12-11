# Builds the player download: a self-contained RE5TheWorld.exe (no .NET install needed) with the
# README, licence and third-party notices, zipped. Output goes to out\release (ignored by git) unless -Out is given.
param([string]$Out = (Join-Path (Split-Path $PSScriptRoot -Parent) "out\release"))
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version
$name = "Resident Evil 5 The World $version"
$stage = Join-Path $Out $name
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
dotnet publish "$root\src\RE5Editor.App" -c Release -r win-x64 --self-contained true -o "$Out\publish" `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -p:GenerateDocumentationFile=false
if ($LASTEXITCODE -ne 0) { throw "publish failed" }
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "$Out\publish\RE5TheWorld.exe" $stage
Get-ChildItem "$Out\publish" -File | Where-Object { $_.Extension -in ".dll" } | Copy-Item -Destination $stage
Copy-Item "$root\release\README.txt" $stage
Copy-Item "$root\release\THIRD-PARTY-NOTICES.txt" $stage
Copy-Item "$root\LICENSE" "$stage\LICENSE.txt"
# Windows line endings so the text files read well in any editor.
foreach ($t in "README.txt", "LICENSE.txt", "THIRD-PARTY-NOTICES.txt") {
  $p = Join-Path $stage $t
  [IO.File]::WriteAllText($p, ([IO.File]::ReadAllText($p) -replace "`r?`n", "`r`n"))
}
$zip = Join-Path $Out "$name.zip"
if (Test-Path $zip) { Remove-Item $zip }
# Windows' own tar writes standard zip entries (forward slashes) that every unzip tool reads.
& "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $Out $name
if ($LASTEXITCODE -ne 0) { throw "zip failed" }
Get-Item $zip | Select-Object FullName, Length
