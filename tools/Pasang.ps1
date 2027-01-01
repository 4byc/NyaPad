# Builds NyaPad and installs it for this Windows user, with a Start menu shortcut. Run again to update.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$target = Join-Path $env:LOCALAPPDATA 'Programs\NyaPad'
$exe = Join-Path $target 'NyaPad.exe'

if (Get-Process NyaPad -ErrorAction SilentlyContinue) {
    Write-Host 'NyaPad masih jalan. Klik kanan ikonnya di dekat jam, pilih Keluar, lalu jalankan skrip ini lagi.'
    exit 1
}

dotnet publish "$root\src\NyaPad.App" -c Release -o $target --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Write-Host 'Build gagal, lihat pesan di atas.'; exit 1 }

$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'NyaPad.lnk'))
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.Save()

# HidHide still lists NyaPad builds from the project folder. Only those are removed; other programs' entries stay.
$cli = 'C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe'
if (Test-Path $cli) {
    $null | & $cli --app-list | Select-String '--app-reg "(.+)"' | ForEach-Object { $_.Matches[0].Groups[1].Value } |
        Where-Object { $_ -like "$root\src\*\NyaPad*.exe" } | ForEach-Object { $null | & $cli --app-unreg $_; Write-Host "Entri lama dihapus: $_" }
}
Write-Host "Terpasang di $target. Buka NyaPad dari Start Menu."
