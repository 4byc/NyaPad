# Builds the installer and installs it for this Windows user. Run again to update.
# The installer closes a running NyaPad by itself, so don't run this during a game.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
& "$PSScriptRoot\Buat-Installer.ps1"
if ($LASTEXITCODE -ne 0) { exit 1 }
$setup = Start-Process msiexec -ArgumentList "/i `"$root\dist\NyaPad-Setup.msi`" /qn /norestart" -Wait -PassThru
if ($setup.ExitCode -ne 0) { Write-Host "Pemasangan gagal (kode $($setup.ExitCode))."; exit 1 }
Write-Host 'Terpasang. Buka NyaPad dari Start Menu.'
