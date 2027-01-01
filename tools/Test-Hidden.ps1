# Membuka controller seperti yang dilakukan game. PowerShell tidak ada di daftar HidHide, jadi hasilnya sama dengan game.
# Tanpa -InstanceId: cek semua controller Sony yang tersambung.
param([string[]]$InstanceId)
$ErrorActionPreference = 'Stop'
Add-Type -Namespace NyaPad -Name Native -MemberDefinition @'
[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
public static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, System.IntPtr security, uint creation, uint flags, System.IntPtr template);
'@
if (-not $InstanceId) {
    $InstanceId = @(Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
        Where-Object { $_.InstanceId -match '^HID\\.*VID(_|&0002)054C.*PID(_|&)(05C4|09CC|0BA0|0CE6|0DF2)' } |
        ForEach-Object { $_.InstanceId })
}
if (-not $InstanceId) { 'Tidak ada controller Sony yang tersambung.'; exit 1 }
foreach ($id in $InstanceId) {
    $path = '\\?\' + $id.Replace('\', '#') + '#{4d1e55b2-f16f-11cf-88cb-001111000030}'
    $handle = [NyaPad.Native]::CreateFileW($path, 3221225472, 3, [IntPtr]::Zero, 3, 0, [IntPtr]::Zero)
    $code = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
    if (-not $handle.IsInvalid) { $handle.Close(); "TERLIHAT      $id" }
    elseif ($code -eq 5) { "TERSEMBUNYI   $id" }
    else { "GAGAL DIBUKA (error $code)   $id" }
}
