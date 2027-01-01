# NyaPad Tahap 1 (Inti) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Program konsol yang membuat DS4 terbaca sebagai controller Xbox 360, menyembunyikan DS4 asli, dan bisa dipakai main lewat USB dan Bluetooth.

**Architecture:** `NyaPad.Core` berisi logika murni (mapping, sesi, catatan device tersembunyi) tanpa menyentuh hardware. `NyaPad.Devices` membungkus SDL, ViGEmBus, dan HidHide di balik antarmuka milik Core. `NyaPad.Console` merangkai keduanya dan nanti diganti aplikasi WPF di tahap 2.

**Tech Stack:** C#, .NET 10, ppy.SDL3-CS 2026.1217.0, Nefarius.ViGEm.Client 1.21.256, Nefarius.Drivers.HidHide 3.5.1, xunit 2.9.3

**Spec:** `docs/superpowers/specs/2027-01-01-nyapad-design.md`

Tahap 2 (aplikasi), 3 (pengaturan), dan 4 (profil per game) mendapat rencana sendiri setelah tahap ini terbukti di hardware.

## Global Constraints

- Target `net10.0-windows`, x64, nullable aktif. Kode berbahasa Inggris, teks untuk pengguna berbahasa Indonesia.
- Berjalan tanpa admin.
- Tidak mengambil kode DSX. Tidak mematikan program lain atau mengubah pengaturannya.
- Entri HidHide yang bukan buatan NyaPad tidak boleh diubah (di PC ini ada `DS4Windows.exe` di daftar aplikasi).
- Controller virtual bertahan 60 detik setelah DS4 putus.
- Waktu proses rata-rata di bawah 2 ms per input.
- Data di `%APPDATA%\NyaPad`, ditulis ke file sementara lalu diganti.
- Commit hanya di repo lokal. Tidak ada push.

## Fakta yang sudah dicek

- ViGEmBus 1.21.442 dan driver HidHide 1.4.181 terpasang, cloak aktif, daftar device tersembunyi kosong.
- Driver HidHide ini tidak memuat kode IOCTL 2056/2057 (sembunyi per proses), jadi perlu catatan sendiri dan pemulihan.
- SDL: stik -32768 (atas/kiri) sampai 32767 (bawah/kanan), trigger 0 sampai 32767.
- `SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS` bawaannya `0`. Harus `1`, kalau tidak input berhenti saat game di depan.
- HidHide membatasi pembukaan device, bukan handle yang sudah terbuka. Program yang lebih dulu membuka DS4 tetap bisa membacanya.

## Review Focus

1. DS4 yang sama tersambung lewat Bluetooth lalu dicolok USB: tetap satu controller Xbox, dan pindah ke sambungan yang tersisa saat salah satunya putus. (Task 2)
2. DS4 putus saat tombol ditekan: semua tombol langsung lepas. (Task 2)
3. NyaPad dimatikan paksa: DS4 bisa dipulihkan, dan device yang disembunyikan pengguna sendiri tetap tersembunyi. (Task 3)
4. File catatan rusak atau kosong: NyaPad tetap jalan dan file lama disimpan. (Task 3)
5. DS4Windows atau DSX sedang jalan: pengguna diberi tahu, bukan dibiarkan bingung dengan input dobel. (Task 5)

## File Structure

```
nyapad/
  NyaPad.slnx, .gitignore, Directory.Build.props
  src/NyaPad.Core/       PadState.cs, XboxState.cs, XboxMapper.cs, Contracts.cs, PadSession.cs,
                         DevicePath.cs, HiddenLedger.cs, ConflictCheck.cs, LatencyMeter.cs
  src/NyaPad.Devices/    SdlPadSource.cs, VigemXboxPad.cs, HidHideHider.cs
  src/NyaPad.Console/    Program.cs
  tests/NyaPad.Tests/    satu file tes per kelas Core
  tools/Test-Hidden.ps1
```

---

### Task 1: Proyek dan mapping DS4 ke Xbox

**Files:**
- Create: solusi dan empat proyek di atas, `.gitignore` (`bin/`, `obj/`, `dist/`, `.vs/`, `*.user`), `PadState.cs`, `XboxState.cs`, `XboxMapper.cs`
- Test: `tests/NyaPad.Tests/XboxMapperTests.cs`

**Interfaces (Produces):**
```csharp
[Flags] enum PadButtons : uint { None=0, Cross=1, Circle=2, Square=4, Triangle=8, L1=16, R1=32, L3=64, R3=128,
  Share=256, Options=512, PS=1024, Touchpad=2048, Up=4096, Down=8192, Left=16384, Right=32768 }
readonly record struct PadState(PadButtons Buttons, short LeftX, short LeftY, short RightX, short RightY,
  short LeftTrigger, short RightTrigger);   // satuan dan arah mengikuti SDL
readonly record struct XboxState(ushort Buttons, short LeftX, short LeftY, short RightX, short RightY,
  byte LeftTrigger, byte RightTrigger);     // satuan dan arah mengikuti XInput
static class XboxMapper { static XboxState Map(in PadState s); }
```

- [ ] **Step 1:** `git init`, buat solusi, proyek, referensi (Devices → Core, Console → keduanya, Tests → Core), dan `.gitignore`.
- [ ] **Step 2:** Tulis tes yang gagal:

```csharp
[Theory]
[InlineData(PadButtons.Cross, 0x1000)]    [InlineData(PadButtons.Circle, 0x2000)]
[InlineData(PadButtons.Square, 0x4000)]   [InlineData(PadButtons.Triangle, 0x8000)]
[InlineData(PadButtons.L1, 0x0100)]       [InlineData(PadButtons.R1, 0x0200)]
[InlineData(PadButtons.L3, 0x0040)]       [InlineData(PadButtons.R3, 0x0080)]
[InlineData(PadButtons.Share, 0x0020)]    [InlineData(PadButtons.Options, 0x0010)]
[InlineData(PadButtons.PS, 0x0400)]       [InlineData(PadButtons.Touchpad, 0)]
[InlineData(PadButtons.Up, 1)] [InlineData(PadButtons.Down, 2)]
[InlineData(PadButtons.Left, 4)] [InlineData(PadButtons.Right, 8)]
[InlineData(PadButtons.Cross | PadButtons.Up, 0x1001)]
public void Maps_buttons(PadButtons input, int expected) =>
    Assert.Equal((ushort)expected, XboxMapper.Map(new PadState { Buttons = input }).Buttons);

[Theory] // SDL: atas negatif. XInput: atas positif.
[InlineData(-32768, 32767)] [InlineData(0, 0)] [InlineData(32767, -32767)]
public void Flips_stick_y(int sdl, int xinput) { /* cek LeftY dan RightY, X tidak berubah */ }

[Theory] [InlineData(0, 0)] [InlineData(32767, 255)] [InlineData(-1, 0)]
public void Scales_triggers(int sdl, int expected) { /* cek LeftTrigger dan RightTrigger */ }
```

- [ ] **Step 3:** `dotnet test` → gagal karena `XboxMapper.Map` belum ada.
- [ ] **Step 4:** Implementasikan `XboxMapper.Map`.
- [ ] **Step 5:** `dotnet test` → semua lulus.
- [ ] **Step 6:** Commit spec, rencana, dan kode: `feat: map DS4 input to Xbox 360`.

### Task 2: Sesi controller

**Files:** Create `Contracts.cs`, `PadSession.cs`. Test: `PadSessionTests.cs` dengan implementasi palsu yang mencatat urutan panggilan.

**Interfaces:**
- Consumes: `PadState`, `XboxState`, `XboxMapper.Map`
- Produces:
```csharp
record PadInfo(uint Id, string Name, string InstanceId, bool IsBluetooth);
interface IVirtualPad : IDisposable { void Submit(in XboxState s); event Action<byte, byte>? Rumble; } // besar, kecil
interface IDeviceHider { void Hide(string instanceId); void Unhide(string instanceId); }
sealed class PadSession(Func<IVirtualPad> createPad, IDeviceHider hider, TimeSpan keepAlive) : IDisposable {
  uint? ActiveId { get; }  bool HasVirtualPad { get; }
  void OnConnected(PadInfo pad);  void OnState(uint id, in PadState s);
  void OnDisconnected(uint id, TimeSpan now);  void Tick(TimeSpan now);
  event Action<uint, byte, byte>? RumbleRequested;   // id aktif, besar, kecil
}
```
`PadSession` dipakai dari satu thread. `Rumble` dari ViGEm datang dari thread lain, jadi penerusannya harus aman antarthread.

- [ ] **Step 1:** Tulis tes yang gagal, satu perilaku per tes:
  - `Connect_hides_device_before_creating_virtual_pad`: urutan catatan `["hide:A", "create"]`.
  - `Hide_failure_creates_no_virtual_pad`: `Hide` melempar, maka exception diteruskan dan `HasVirtualPad` false.
  - `State_is_mapped_and_submitted`: Cross dikirim, `Submit` menerima `Buttons == 0x1000`.
  - `Second_connection_is_hidden_but_ignored`: id 2 juga disembunyikan, input id 2 tidak pernah di-`Submit`, dan hanya satu `create`.
  - `Losing_active_pad_promotes_the_other`: id 1 putus, `ActiveId == 2`, tanpa `create` baru.
  - `Disconnect_releases_all_buttons`: `Submit` terakhir sama dengan `default(XboxState)`.
  - `Virtual_pad_survives_59s_and_goes_at_60s`: putus di t=0. `Tick(59s)` masih ada, `Tick(60s)` sudah di-dispose.
  - `Reconnect_within_keepalive_reuses_virtual_pad`: total satu `create`, dan `Tick` setelah 60 detik tidak menghapusnya.
  - `Dispose_unhides_everything_it_hid`: `Unhide` dipanggil untuk tiap instance yang disembunyikan, termasuk yang sudah putus.
  - `Rumble_goes_to_active_pad` dan `Rumble_without_active_pad_is_dropped`.
- [ ] **Step 2:** `dotnet test --filter PadSessionTests` → gagal.
- [ ] **Step 3:** Implementasikan. Saat controller pengganti naik, kirim `default(XboxState)` lebih dulu.
- [ ] **Step 4:** `dotnet test` → semua lulus.
- [ ] **Step 5:** Commit: `feat: add controller session with keep-alive and failover`.

### Task 3: Sembunyikan dan pulihkan DS4 asli

**Files:** Create `DevicePath.cs`, `HiddenLedger.cs`, `src/NyaPad.Devices/HidHideHider.cs`, `tools/Test-Hidden.ps1`. Test: `DevicePathTests.cs`, `HiddenLedgerTests.cs`.

**Interfaces:**
- Consumes: `IDeviceHider`
- Produces:
```csharp
static class DevicePath { static string ToInstanceId(string interfacePath); } // FormatException kalau bukan path HID
sealed class HiddenLedger(string filePath) { IReadOnlyList<string> Load(); void Add(string id); void Remove(string id); }
sealed class HidHideHider(HiddenLedger ledger, string ownExePath) : IDeviceHider {
  static bool IsDriverReady { get; }  void Prepare();  int RestoreLeftovers();  /* + Hide, Unhide */ }
```

Aturan `HidHideHider`, memakai `HidHideControlService`:
- `Prepare`: daftarkan `ownExePath` kalau belum ada, dan nyalakan `IsActive` kalau mati.
- `Hide`: kalau device sudah ada di `BlockedInstanceIds`, itu milik pengguna. Jangan catat dan jangan dipulihkan. Selain itu, tulis ke ledger **sebelum** memblokir, supaya crash di antaranya tetap bisa dipulihkan.
- `Unhide` dan `RestoreLeftovers`: hanya melepas yang ada di ledger.

- [ ] **Step 1:** Tes `DevicePath` yang gagal:

```csharp
[Theory]
[InlineData(@"\\?\hid#vid_054c&pid_09cc&mi_03#a&39fbc879&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
            @"HID\VID_054C&PID_09CC&MI_03\A&39FBC879&0&0000")]
[InlineData(@"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&09cc#b&2ec885bd&7&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
            @"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&09CC\B&2EC885BD&7&0000")]
public void Converts_usb_and_bluetooth_paths(string path, string expected) =>
    Assert.Equal(expected, DevicePath.ToInstanceId(path));
```
  Ditambah: string kosong dan `"XInput#0"` melempar `FormatException`.

- [ ] **Step 2:** Tes `HiddenLedger` yang gagal: `Add` lalu `Load` di instance baru mengembalikan id. `Add` dua kali tidak dobel. `Remove` menghapus. File tidak ada → daftar kosong. File rusak (`"{{{"`) dan file 0 byte → daftar kosong, dan isi lamanya tersimpan di `<file>.bad`.
- [ ] **Step 3:** Implementasikan keduanya (ledger = array JSON) → `dotnet test` lulus.
- [ ] **Step 4:** Implementasikan `HidHideHider`.
- [ ] **Step 5:** `Test-Hidden.ps1 -InstanceId <id>`: membuka device HID itu dengan `CreateFile` (baca/tulis, berbagi penuh) dan mencetak `TERSEMBUNYI` kalau ditolak atau `TERLIHAT` kalau berhasil. PowerShell tidak ada di daftar HidHide, jadi mewakili sebuah game.
- [ ] **Step 6:** Commit: `feat: hide the real controller and restore only what we hid`.

### Task 4: Pembaca SDL dan Xbox virtual

**Files:** Create `SdlPadSource.cs`, `VigemXboxPad.cs`.

**Interfaces:**
- Consumes: `PadInfo`, `PadState`, `IVirtualPad`, `DevicePath.ToInstanceId`
- Produces:
```csharp
sealed class SdlPadSource : IDisposable {   // semua panggilan dari thread yang membuatnya
  event Action<PadInfo>? Connected;  event Action<uint>? Disconnected;
  event Action<uint, PadState, ulong>? StateChanged;   // ulong = waktu event SDL dalam ns
  void Poll();  void Rumble(uint id, byte large, byte small);
  int? BatteryPercent(uint id); }
sealed class VigemXboxPad(ViGEmClient client) : IVirtualPad;
```

- [ ] **Step 1:** `SdlPadSource`:
  - Sebelum `SDL_Init(SDL_INIT_GAMEPAD)`, set `SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS` ke `1`.
  - Hanya terima vendor `0x054C` dengan product `0x05C4`, `0x09CC`, atau `0x0BA0`. Controller Xbox virtual otomatis terabaikan.
  - `Poll` menghabiskan antrean event, lalu mengirim paling banyak satu `StateChanged` per controller berisi keadaan terbaru.
  - Getaran: byte × 257, large = frekuensi rendah, durasi 5000 ms. Selama nilainya bukan nol, kirim ulang sebelum habis.
- [ ] **Step 2:** `VigemXboxPad`: `AutoSubmitReport = false`, `Submit` mengisi tombol lewat `SetButtonsFull` lalu stik dan trigger, kemudian satu `SubmitReport`. `FeedbackReceived` diteruskan ke `Rumble`.
- [ ] **Step 3:** `dotnet build` → 0 error, 0 warning. Cocokkan nama anggota SDL dengan `SDL3-CS.xml` di paketnya, bukan dari ingatan.
- [ ] **Step 4:** Commit: `feat: read DS4 through SDL and drive a virtual Xbox pad`.

### Task 5: Program konsol

**Files:** Create `ConflictCheck.cs`, `LatencyMeter.cs`, `Program.cs`. Test: `ConflictCheckTests.cs`, `LatencyMeterTests.cs`.

**Interfaces (Produces):**
```csharp
static class ConflictCheck { static IReadOnlyList<string> Find(IEnumerable<string> processNames); } // nama yang ditampilkan
sealed class LatencyMeter { void Add(double ms); double AverageMs { get; } double MaxMs { get; } int Count { get; } void Reset(); }
```

- [ ] **Step 1:** Tes yang gagal: `Find(["ds4windows", "DSX", "explorer"])` → `["DS4Windows", "DSX"]`. `DualSenseX` → `"DSX"`. `steam` → `"Steam (Steam Input)"`. Tidak peka huruf besar/kecil dan tidak dobel. `LatencyMeter` kosong → rata-rata 0. Nilai 1 dan 3 → rata-rata 2, maksimum 3.
- [ ] **Step 2:** Implementasikan → `dotnet test` lulus.
- [ ] **Step 3:** `Program.cs`:
  - `NyaPad.Console` menjalankan. `NyaPad.Console pulihkan` memanggil `RestoreLeftovers`, mencetak jumlahnya, lalu keluar.
  - Hanya satu instance (mutex bernama `NyaPad`).
  - Urutan mulai: cek ViGEmBus dan HidHide, `RestoreLeftovers`, `Prepare`, tampilkan bentrokan, lalu loop `Poll` + `Tick` dengan jeda 1 ms.
  - Driver tidak ada → pesan yang menyebut nama drivernya, exit code 2, tanpa stack trace.
  - Ctrl+C, jendela ditutup, dan logoff (`PosixSignalRegistration` untuk SIGINT, SIGHUP, SIGTERM) men-dispose sesi sebelum keluar.
  - Tampilkan sambungan, baterai, dan tiap 5 detik rata-rata serta maksimum waktu dari event SDL sampai `SubmitReport` selesai.
- [ ] **Step 4:** Tanpa controller: jalankan, Ctrl+C, lalu `HidHideCLI --app-list --dev-list` → `DS4Windows.exe` masih ada dan tidak ada device tersembunyi.
- [ ] **Step 5:** Commit: `feat: add console host`.

### Task 6: Bukti di hardware

Dikerjakan bersama pemilik. Tutup DS4Windows dan DualSenseX lewat menunya sendiri sebelum mulai. Hasil dicatat di `docs/hasil-tahap-1.md`.

- [ ] **Step 1: HidHide tanpa admin.** Jalankan dari terminal biasa dengan DS4 di USB. Kalau mengubah HidHide ditolak, berhenti dan bahas dengan pemilik, karena spec mensyaratkan izin admin hanya saat setup.
- [ ] **Step 2: USB.** `joy.cpl` menampilkan controller Xbox dan semua tombol, stik, serta trigger benar. `Test-Hidden.ps1` mencetak `TERSEMBUNYI`.
- [ ] **Step 3: Bluetooth.** Ulangi Step 2.
- [ ] **Step 4: Keluar dan crash.** Setelah Ctrl+C, `Test-Hidden.ps1` mencetak `TERLIHAT`. Setelah proses NyaPad dimatikan paksa, jalankan `pulihkan`, hasilnya juga `TERLIHAT`.
- [ ] **Step 5: Putus-nyambung di dalam game.** Cabut dan sambungkan lagi dalam 60 detik. Kontrol kembali tanpa membuka ulang game, dan tidak ada tombol tersangkut. Coba juga Bluetooth lalu colok USB.
- [ ] **Step 6: Main.** Tekken 7 dan Sekiro: kontrol, getaran, tanpa input dobel. Satu sesi minimal 30 menit, rata-rata waktu proses di bawah 2 ms.
- [ ] **Step 7:** Commit hasilnya: `docs: record stage 1 hardware results`. Kalau semua lulus, tulis rencana tahap 2.
