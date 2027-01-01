# NyaPad Tahap 2 (Aplikasi) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** NyaPad menjadi aplikasi Windows dengan jendela, Nya, ikon tray, dan setup sekali di awal, menggantikan program konsol tahap 1.

**Architecture:** Loop controller dari `Program.cs` pindah ke `PadEngine` di Core, yang berjalan di thread sendiri dan menerbitkan status yang tidak berubah (immutable). Aplikasi WPF hanya membaca status itu lewat timer, jadi tampilan yang lambat tidak bisa memperlambat input. Komponen visual disalin dari Nyanitor.

**Tech Stack:** C#, .NET 10, WPF, `NotifyIcon` dari WinForms (bawaan .NET), xunit. Tidak ada paket baru.

**Spec:** `docs/superpowers/specs/2027-01-01-nyapad-design.md`. Hasil tahap 1: `docs/hasil-tahap-1.md`.

## Global Constraints

- Semua Global Constraints tahap 1 tetap berlaku: tanpa admin, entri HidHide milik orang lain tidak diubah, keep-alive 60 detik, commit lokal tanpa push.
- Teks aplikasi berbahasa Indonesia, kode berbahasa Inggris.
- Menutup jendela membuatnya tetap di tray. Keluar hanya lewat menu tray atau shutdown Windows.
- Tidak ada program lain yang dimatikan atau diubah pengaturannya. Hanya memberi tahu.
- Warna hanya ditulis di `Theme.cs`. Versi 1 memakai tema Midnight saja.
- Belum ada remap, pengaturan lampu, gyro, atau profil. Itu tahap 3 dan 4, dan tidak ditampilkan sebagai tombol mati.

## Review Focus

1. Windows dimatikan atau logoff saat NyaPad jalan: DS4 terlihat lagi setelah PC menyala. (Task 2)
2. Error di tengah permainan: aplikasi tetap terbuka, menjelaskan masalahnya, dan DS4 dipulihkan. (Task 1)
3. Driver belum ada saat setup, lalu dipasang: tombol "Cek lagi" berhasil tanpa membuka ulang aplikasi. (Task 1, 4)
4. NyaPad dibuka dua kali: jendela yang sudah ada muncul, tidak ada sesi kedua. (Task 2)
5. PC tidur lalu bangun: controller bisa dipakai lagi tanpa membuka ulang aplikasi. (Task 6)

## File Structure

```
src/NyaPad.Core/     IPadSource.cs, PadEngine.cs, EngineStatus.cs, NyaMood.cs, NyaArt.cs, AppSettings.cs, AppLog.cs
src/NyaPad.Devices/  EngineFactory.cs  (+ HidHideHider: pulihkan status cloak)
src/NyaPad.App/      App.xaml(.cs), MainWindow.xaml(.cs), Theme.cs, Ui.cs, NyaView.cs, TrayIcon.cs, SingleInstance.cs,
                     Autostart.cs, HomePage.cs, PadView.cs, SetupPage.cs, SettingsPage.cs
assets/              nya.txt, nyapad.ico   (disalin dari Nyanitor)
tools/               Pasang.ps1
```
`src/NyaPad.Console` dihapus di Task 6.

---

### Task 1: Mesin di latar belakang

**Interfaces:**
- Consumes: `PadSession`, `LatencyMeter`, `ConflictCheck`, `HidHideHider`, `SdlPadSource`, `VigemXboxPad`
- Produces:
```csharp
interface IPadSource : IDisposable { /* anggota publik SdlPadSource: Connected, Disconnected, StateChanged, Problem, Poll, Rumble, BatteryPercent, NowNs */ }
enum EngineState { Stopped, Starting, Running, DriverMissing, Failed }
enum Driver { ViGEmBus, HidHide }
sealed class DriverMissingException(Driver driver) : Exception;
sealed record EngineParts(Func<IVirtualPad> CreatePad, IDeviceHider Hider, Func<IPadSource> CreateSource, int Restored, string? DamagedLedger, IDisposable Resources);
sealed record EngineStatus(EngineState State, Driver? MissingDriver, string? Error, PadInfo? Pad, int? Battery,
  bool WaitingForReturn, PadState Input, double LatencyMs, IReadOnlyList<string> Conflicts, string? Problem);
sealed class PadEngine(Func<EngineParts> build, Func<IEnumerable<string>> processNames) : IDisposable {
  EngineStatus Status { get; }  void Start();  void Stop(); }   // Stop menunggu sampai DS4 dipulihkan, maksimal 4 detik
static class EngineFactory { static EngineParts Build(string dataFolder, string exePath); }
```

- [ ] **Step 1:** Tes yang gagal di `PadEngineTests.cs`, memakai sumber, pad, dan penyembunyi palsu:
  - `Start_reaches_running`, `Connected_pad_shows_in_status`, `Input_shows_in_status`.
  - `Battery_is_read_again_later`: null saat tersambung, lalu 80, maka status menjadi 80 (dibaca tiap 5 detik, jeda bisa disuntikkan).
  - `Lost_pad_shows_waiting`: `Pad` null dan `WaitingForReturn` true. Setelah keep-alive habis, false.
  - `Missing_driver_is_reported_and_start_works_after_installing`: `build` pertama melempar `DriverMissingException`, `Start` kedua mencapai `Running`.
  - `Error_in_the_loop_restores_the_controller`: `Poll` melempar, maka state `Failed`, `Error` terisi, dan `Unhide` terpanggil.
  - `Stop_restores_the_controller_before_it_returns`, `Stop_twice_is_fine`, `Start_twice_keeps_one_session`.
  - `Conflicts_are_checked_again_while_running`: program yang muncul belakangan masuk `Conflicts` (tiap 10 detik, bisa disuntikkan).
- [ ] **Step 2:** `dotnet test --filter PadEngineTests` → gagal.
- [ ] **Step 3:** Implementasikan. SDL dibuat, dipakai, dan di-dispose di thread mesin. Status diganti sebagai satu objek utuh, jadi pembaca tidak perlu lock.
- [ ] **Step 4:** `HidHideHider`: kalau cloak tadinya mati dan NyaPad yang menyalakannya, matikan lagi saat selesai. Tes: `Cloak_turned_on_by_us_is_turned_off_again` dan `Cloak_that_was_on_stays_on`.
- [ ] **Step 5:** Program konsol memakai `PadEngine`. `dotnet test` lulus dan DS4 tetap terbaca. Commit: `refactor: run the controller loop in a background engine`.

### Task 2: Jendela, tray, dan shutdown

**Interfaces:**
- Consumes: `PadEngine`
- Produces: `MainWindow.Open(Page page)` dengan `enum Page { Home, Setup, Settings }`; `NyaView.Face(Mood mood, double size)`; `NyaMood.For(EngineStatus s) : Mood` dan `NyaMood.Say(EngineStatus s) : string`

- [ ] **Step 1:** Tes yang gagal untuk `NyaMood.For`: driver hilang atau gagal → `Panic`. Ada bentrokan, masalah, atau baterai ≤ 15% → `Worried`. Tersambung → `Happy`. Menunggu atau belum ada controller → `Unsure`. Mulai → `Busy`. Urutannya sesuai daftar ini.
- [ ] **Step 2:** Implementasikan, lalu salin dan sesuaikan `Theme`, `Ui`, `NyaView`, `NyaArt`, `SingleInstance`, gaya di `App.xaml`, `nya.txt`, dan ikon dari Nyanitor.
- [ ] **Step 3:** Jendela 900 × 640, minimal 620 × 480, sidebar: Utama, Pengaturan. `--tray` memulai tanpa jendela.
- [ ] **Step 4:** Tray: klik membuka jendela. Menu: `Buka NyaPad`, `Keluar`. Keterangan saat disorot: status dan baterai. Saat jendela ditutup pertama kali, tampilkan sekali: "NyaPad tetap jalan di sini."
- [ ] **Step 5:** `Application.SessionEnding` dan `Keluar` sama-sama memanggil `PadEngine.Stop()`. Error tak terduga dicatat ke `%APPDATA%\NyaPad\nyapad.log` (maksimal 1 MB, satu file lama disimpan).
- [ ] **Step 6:** Opsi `--screenshot <folder>` menggambar tiap halaman dengan status contoh, tanpa menyalakan mesin. Lihat hasilnya.
- [ ] **Step 7:** Commit: `feat: add app window, tray icon and clean shutdown`.

### Task 3: Halaman Utama

**Interfaces:** Consumes `EngineStatus`, `NyaView`. Produces `PadView : FrameworkElement` dengan `void Show(PadState state)`.

```
+-----------+--------------------------------------------------+
| (Nya)     |  Utama                                           |
| NyaPad    |  +--------------------------------------------+  |
|           |  | (Nya)  Siap main!                          |  |
| > Utama   |  |        DS4 - Bluetooth - Baterai 80%       |  |
|           |  |        Terbaca sebagai Xbox                |  |
|           |  +--------------------------------------------+  |
|           |  +--------------------------------------------+  |
|           |  |   [L2]                             [R2]    |  |
| Pengaturan|  |   gambar DS4, tombol menyala saat ditekan  |  |
|           |  +--------------------------------------------+  |
+-----------+--------------------------------------------------+
```

- [ ] **Step 1:** Kartu status dengan Nya. Teks untuk tiap keadaan: siap, menunggu controller, terputus (60 detik), driver hilang, gagal. Kartu kuning untuk bentrokan, berisi cara mengatasinya.
- [ ] **Step 2:** `PadView`: DS4 digambar dengan vektor. Tombol menyala, stik bergerak, L2/R2 terisi sesuai tekanan. Diperbarui 30 kali per detik, dan berhenti saat jendela tidak terlihat.
- [ ] **Step 3:** Screenshot tiap keadaan pada 900 × 640 dan 620 × 480. Periksa teks terpotong dan kontras.
- [ ] **Step 4:** Commit: `feat: add home page with live controller view`.

### Task 4: Setup pertama

**Interfaces:**
```csharp
enum SetupStep { Driver, Controller, Conflicts, Test, Done }
static class SetupFlow { static SetupStep Next(EngineStatus s, bool conflictsAccepted, bool testPassed); }
sealed class ButtonTest { void Add(PadState s); bool Passed { get; } }   // lulus: ✕ ○ □ △ dan kedua stik digerakkan
sealed record AppSettings(bool SetupDone, bool TrayHintShown) { static AppSettings Load(string file); void Save(string file); }
```

- [ ] **Step 1:** Tes yang gagal: langkah yang sudah beres dilewati, driver yang hilang selalu kembali ke `Driver`, tanpa bentrokan langsung ke `Test`, controller putus kembali ke `Controller`. `ButtonTest` lulus hanya setelah semuanya terbaca. `AppSettings` yang rusak kembali ke bawaan, dan file lamanya disimpan.
- [ ] **Step 2:** Implementasikan logikanya → lulus.
- [ ] **Step 3:** Halamannya, satu langkah per layar:
  - **Driver:** status ViGEmBus dan HidHide, tombol ke halaman unduhan resmi, tombol `Cek lagi`.
  - **Controller:** colok USB, atau tahan SHARE + PS sampai lampu berkedip cepat, dengan tombol yang membuka pengaturan Bluetooth Windows.
  - **Bentrokan:** nama program dan cara mengatasinya, lalu `Lanjut saja`.
  - **Tes tombol:** `PadView` dan daftar yang belum ditekan, ditambah `Lewati`.
- [ ] **Step 4:** Setup terbuka sendiri hanya kalau `SetupDone` masih false. Commit: `feat: add first-run setup`.

### Task 5: Pengaturan

- [ ] **Step 1:** `Autostart` di `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, nilai `NyaPad`, isi `"<exe>" --tray`. Tes memakai kunci registry sementara: nyala, mati, dan path lama dianggap mati. Bawaannya **mati**.
- [ ] **Step 2:** Halaman: `Jalan bersama Windows`, `Ulangi setup`, `Pulihkan controller` (menghentikan mesin, memulihkan, menampilkan jumlahnya, lalu tombol `Mulai lagi`), `Buka folder log`, dan versi.
- [ ] **Step 3:** Commit: `feat: add settings page`.

### Task 6: Pasang dan bukti di hardware

- [ ] **Step 1:** `tools/Pasang.ps1`: `dotnet publish` ke `%LOCALAPPDATA%\Programs\NyaPad`, buat shortcut Start Menu, dan hapus hanya entri HidHide milik build lama NyaPad. NyaPad yang sedang jalan diminta ditutup dulu, tidak dimatikan paksa. Hapus `src/NyaPad.Console`.
- [ ] **Step 2:** Bersama pemilik, hasilnya dicatat di `docs/hasil-tahap-2.md`:
  - Setup dari awal sampai selesai.
  - Jendela ditutup, game tetap menerima input. `Keluar` memunculkan DS4 lagi.
  - Restart PC saat NyaPad jalan: DS4 terlihat setelah menyala.
  - PC tidur lalu bangun: controller bisa dipakai lagi.
  - `Jalan bersama Windows` berfungsi setelah restart.
  - Main 30 menit dengan jendela terbuka, waktu proses rata-rata di bawah 2 ms. Sekiro kalau sempat.
- [ ] **Step 3:** Pemeriksaan akhir oleh reviewer baru, perbaiki temuannya, lalu commit `docs: record stage 2 results`.
