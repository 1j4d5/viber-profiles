# Builds dist\ViberProfiles.exe. Close Viber Profiles before running this.
$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'dist'
dotnet build (Join-Path $PSScriptRoot 'ViberProfiles.csproj') -c Release -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host "Built $out\ViberProfiles.exe"
