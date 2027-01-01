# Builds dist\NyaPad-Setup.msi, with .NET inside. Installs nothing.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$app = Join-Path $root 'dist\app'
if (Test-Path $app) { Remove-Item $app -Recurse }
dotnet publish "$root\src\NyaPad.App" -c Release -o $app --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Write-Host 'Build gagal, lihat pesan di atas.'; exit 1 }
dotnet build "$root\installer" -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Write-Host 'Installer gagal dibuat, lihat pesan di atas.'; exit 1 }
Write-Host "Jadi: $root\dist\NyaPad-Setup.msi"
