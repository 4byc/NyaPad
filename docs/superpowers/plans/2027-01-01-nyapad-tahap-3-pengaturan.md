# NyaPad Tahap 3 (Pengaturan Controller) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pemilik bisa mengatur lampu, tombol, stik, getaran, gyro, touchpad, dan mode output DS4 dari NyaPad.

**Architecture:** Semua pengaturan ada di satu `Profile` yang tidak berubah (immutable) dan disimpan sebagai JSON. Halaman mengganti profil secara utuh, lalu `PadEngine` membacanya di putaran berikutnya. Perhitungannya fungsi murni di Core, sehingga bisa dites tanpa hardware.

**Tech Stack:** C#, .NET 10, WPF, SDL3, ViGEm, `SendInput` dari Windows. Tidak ada paket baru.

**Spec:** `docs/superpowers/specs/2027-01-01-nyapad-design.md`. Hasil sebelumnya: `docs/hasil-tahap-2.md`.

## Global Constraints

- Semua Global Constraints tahap 1 dan 2 tetap berlaku: tanpa admin, commit lokal tanpa push, entri HidHide milik program lain tidak diubah, teks Inggris sebagai bahasa utama dengan pilihan bahasa Indonesia (`L.T("English", "Indonesia")`), warna tampilan hanya di `Theme.cs`.
- Lampu dikerjakan paling dulu dan dipasang untuk dicoba pemilik sebelum bagian lain.
- Profil bawaan bekerja persis seperti tahap 2: lampu biru `#0000FF` penuh, tanpa remap, deadzone 0, getaran 100%, gyro dan touchpad mati, mode Xbox.
- Perubahan langsung terasa dan tersimpan sendiri. Tidak ada tombol Simpan.
- Waktu proses rata-rata tetap di bawah 2 ms.
- Hanya satu profil di tahap ini. Banyak profil dan ganti otomatis per game masuk tahap 4.
- Halaman tetap sederhana: deadzone dan kurva stik hanya ada di bagian "Lanjutan".

## Review Focus

1. Efek lampu aktif lewat Bluetooth saat main: input tidak jadi lambat dan getaran tetap jalan. (Task 1, 2)
2. Tombol diremap atau mode diganti saat tombol sedang ditahan: tidak ada tombol atau klik mouse yang tersangkut. (Task 3, 5, 6)
3. File profil rusak atau dikunci program lain: NyaPad tetap terbuka dan file lama tidak hilang. (Task 1)
4. Mode PlayStation: NyaPad tidak membaca DS4 virtual buatannya sendiri. (Task 6)
5. Mode Asli, lalu NyaPad ditutup atau modenya diganti lagi: DS4 terlihat, atau disembunyikan lagi, sesuai modenya. (Task 6)

## File Structure

```
src/NyaPad.Core/     Profile.cs, ProfileStore.cs, LightEffect.cs, ProfileMapper.cs, MouseMotion.cs
src/NyaPad.Devices/  SdlPadSource.cs (lampu, sensor, touchpad), VigemDs4Pad.cs, WindowsMouse.cs
src/NyaPad.App/      LightPage.cs, ControlPage.cs, Ui.cs (slider, pilihan)
```

---

### Task 1: Profil dan mesin lampu

**Interfaces:**
```csharp
readonly record struct Rgb(byte R, byte G, byte B) { static Rgb FromHue(double hue, double saturation); (double Hue, double Saturation) ToHue(); }
enum LightMode { Solid, Breathing, Rainbow }
sealed record LightSettings(Rgb Color, int Brightness, LightMode Mode, bool LowBatteryWarning);   // Brightness 0-100
sealed record Profile { LightSettings Light; static readonly Profile Default; }                    // bertambah di task berikutnya
sealed class ProfileStore(string file) { string? Problem { get; } Profile Load(); void Save(Profile p); }
static class LightEffect { static Rgb At(LightSettings s, TimeSpan time, int? battery, bool charging); }
// IPadSource: void SetLight(uint id, Rgb color);  bool IsCharging(uint id);
// PadEngine: Profile Profile { get; set; }        // boleh diganti dari thread jendela
```

- [ ] **Step 1:** Tes yang gagal:
  - `LightEffect`: `Solid` dengan `#FF5FA2` dan kecerahan 50 menjadi setengahnya. Kecerahan 0 menjadi `#000000` di semua mode. `Breathing` berputar 4 detik dan tidak pernah melebihi kecerahan pilihan. `Rainbow` berputar 8 detik dan warnanya di detik 0 dan 8 sama.
  - Baterai ≤ 15% dan peringatan nyala: merah `#FF0000`, mengikuti kecerahan. Tidak berlaku saat sedang diisi, baterai tidak diketahui, atau kecerahan 0.
  - `Rgb`: bolak-balik ke hue untuk merah, hijau, biru, putih, dan pink Nya `#FF5FA2` (selisih maksimal 1).
  - `ProfileStore`: simpan lalu baca sama; file rusak menjadi bawaan dan salinannya disimpan sebagai `.bad`; file terkunci menjadi bawaan dan file tidak berubah; kecerahan di luar 0-100 dibatasi; isian yang belum dikenal diabaikan.
  - `PadEngine`: warna dikirim saat controller tersambung dan saat profil berubah; warna yang sama tidak dikirim ulang; maksimal 20 kiriman per detik.
- [ ] **Step 2:** Implementasikan. Warna tetap yang ada di `SdlPadSource.Open` dihapus, karena sekarang mesin yang mengaturnya.
- [ ] **Step 3:** Ukur di DS4 lewat Bluetooth selama 60 detik dengan mode Rainbow sambil menekan tombol dan dengan getaran. Rata-rata di bawah 2 ms. Kalau tidak, turunkan batas kiriman lalu catat angkanya.
- [ ] **Step 4:** Commit: `feat: add profile storage and light effects`.

### Task 2: Halaman Lampu, lalu dipasang

```
+------------+------------------------------------------+
| (Nya)      |  Lampu                                   |
| NyaPad     |  +------------------------------------+  |
|            |  |  gambar DS4, lampunya ikut warna   |  |
| > Utama    |  +------------------------------------+  |
| > Lampu    |  Warna   o o o o o o o o                 |
|            |  Hue     [======|===============]        |
|            |  Pekat   [==============|=======]        |
|            |  Terang  [=================|====] 80%    |
|            |  Efek    (Tetap) (Berdenyut) (Pelangi)   |
| Pengaturan |  [v] Merah kalau baterai tinggal sedikit |
+------------+------------------------------------------+
```

- [ ] **Step 1:** Tambah slider dan tombol pilihan bergaya NyaPad di `App.xaml` dan `Ui.cs`. Bisa dipakai dengan keyboard.
- [ ] **Step 2:** Halamannya. Delapan warna siap pakai: pink Nya, merah, oranye, kuning, hijau, biru muda, ungu, putih. Slider warna dan kepekatan tidak aktif di mode Pelangi.
- [ ] **Step 3:** `PadView` menggambar lampu sesuai warna yang sedang dikirim, juga di halaman Utama.
- [ ] **Step 4:** Penyimpanan ditunda 500 ms setelah perubahan terakhir, dan selalu dijalankan saat keluar atau Windows ditutup.
- [ ] **Step 5:** Periksa screenshot 900 × 640 dan 620 × 480. Commit: `feat: add light page`.
- [ ] **Step 6:** Pasang, lalu pemilik mencoba: warna, kecerahan 0, tiap efek, dan warna yang sama setelah NyaPad dibuka ulang. Pekerjaan berikutnya lanjut tanpa menunggu hasilnya.

### Task 3: Remap, stik, dan getaran

**Interfaces:**
```csharp
enum PadInput { Cross, Circle, Square, Triangle, L1, R1, L2, R2, L3, R3, Share, Options, PS, Touchpad, Up, Down, Left, Right }
enum StickCurve { Linear, Smooth, Fast }          // keluaran = x, x^1.5, x^0.7
sealed record StickSettings(int DeadZone, StickCurve Curve);                                       // DeadZone 0-40 persen
// Profile: IReadOnlyDictionary<PadInput, PadInput?> Remap;  StickSettings LeftStick, RightStick;  int Rumble (0-100)
static class ProfileMapper { static PadState Map(in PadState s, Profile p); static byte Rumble(byte motor, Profile p); }
```

- [ ] **Step 1:** Tes yang gagal: bawaan tidak mengubah apa pun; ✕ menjadi ○ tidak ikut menekan ✕; dua tombol ke tujuan yang sama, salah satunya dilepas, tetap tertekan; `null` mematikan tombol; L2 ke R2 membawa nilai analog; L2 ke tombol aktif mulai 50%; tombol ke L2 menjadi 32767; deadzone berbentuk lingkaran dan keluarannya mulai dari 0 di tepinya; stik penuh tetap penuh di semua kurva; arah stik tidak berubah; getaran 50% menjadi setengahnya dan 0 menjadi mati.
- [ ] **Step 2:** Tes `PadEngine`: profil yang diganti saat tombol ditahan langsung mengirim keadaan baru, jadi tombol lama terlepas tanpa menunggu gerakan berikutnya.
- [ ] **Step 3:** Implementasikan. Urutannya: stik, remap, lalu pemetaan Xbox. Halaman Utama tetap menampilkan tombol asli yang ditekan. Commit: `feat: add remapping, stick and rumble settings`.

### Task 4: Halaman Kontrol

- [ ] **Step 1:** Remap: daftar tombol dengan pilihan tujuan, termasuk `Mati`. Baris yang sudah diubah ditandai, dan baris tombol yang sedang ditekan menyala supaya mudah dicari. Ada `Kembalikan semua`.
- [ ] **Step 2:** Slider getaran dengan `Coba getaran` (0,5 detik).
- [ ] **Step 3:** Bagian `Lanjutan` yang tertutup di awal: deadzone dan kurva tiap stik, dengan titik posisi stik yang bergerak langsung.
- [ ] **Step 4:** Kalau tidak ada tombol yang masih menghasilkan ✕ atau ○, tampilkan peringatan. Tetap boleh dipakai.
- [ ] **Step 5:** Periksa screenshot kedua ukuran. Commit: `feat: add control page`.

### Task 5: Gyro dan touchpad sebagai mouse

**Interfaces:**
```csharp
enum GyroMode { Off, WhileL2, Always }
sealed record MouseSettings(GyroMode Gyro, int GyroSpeed, bool Touchpad, int TouchpadSpeed);       // kecepatan 1-100
readonly record struct MotionSample(float YawPerSecond, float PitchPerSecond, TimeSpan Elapsed);   // radian
sealed class MouseMotion { (int X, int Y) Gyro(MotionSample m, MouseSettings s, bool l2); (int X, int Y) Touch(float x, float y, bool down, MouseSettings s); }
interface IMouse { void Move(int x, int y); void Button(bool left, bool down); }
```

- [ ] **Step 1:** Tes yang gagal: `Off` tidak bergerak; `WhileL2` hanya saat L2 ditekan minimal 25%; sisa pecahan dikumpulkan, jadi gerakan pelan tidak hilang; controller diam (di bawah 0,02 rad/detik) tidak menggerakkan mouse; sentuhan pertama tidak membuat kursor melompat; klik touchpad menjadi klik kiri; klik dilepas saat controller putus, pengaturan dimatikan, atau mesin berhenti.
- [ ] **Step 2:** Implementasikan dengan `SendInput`. Sensor DS4 hanya dinyalakan kalau gyro dipakai, karena menambah data Bluetooth.
- [ ] **Step 3:** Kartu `Gerak dan touchpad` di halaman Kontrol, dengan catatan bahwa mouse ini tidak bekerja di program yang berjalan sebagai admin. Commit: `feat: add gyro and touchpad mouse`.

### Task 6: Mode PlayStation dan Asli

**Interfaces:**
```csharp
enum OutputMode { Xbox, PlayStation, Native }
// Profile: OutputMode Output
// IVirtualPad: void Submit(in PadState state);      // tiap pad memetakan sendiri
// EngineParts: Func<OutputMode, IVirtualPad> CreatePad
```

- [ ] **Step 1:** Tes yang gagal:
  - `PadSession`: Xbox ke PlayStation melepas pad lama sebelum membuat yang baru, dan DS4 tetap tersembunyi. Ke `Native`: pad virtual dilepas, baru DS4 ditampilkan. Dari `Native` ke Xbox: DS4 disembunyikan dulu, baru pad dibuat. Mode diganti tanpa controller berlaku saat controller tersambung.
  - Pemetaan DS4: D-pad delapan arah, stik 0-255 dengan tengah 128, L2/R2 analog beserta tombolnya, PS, dan klik touchpad.
- [ ] **Step 2:** `VigemDs4Pad`. `SdlPadSource` mengabaikan controller yang dibuat ViGEm, dicek lewat `IsVirtual` dari `Nefarius.Utilities.DeviceManagement`, bukan lewat nomor produknya, karena DS4 v1 asli memakai nomor yang sama.
- [ ] **Step 3:** Pilihan mode di halaman Kontrol dengan penjelasan satu kalimat. Saat diganti: "Kalau game sedang jalan, mungkin perlu dibuka ulang." Di mode Asli, pengaturan yang tidak berlaku dibuat redup dengan alasannya. Halaman Utama menampilkan mode yang sebenarnya.
- [ ] **Step 4:** Commit: `feat: add PlayStation and native output modes`.

### Task 8: Profil dan ganti otomatis (inti)

- `ProfileEntry(Id, Name, Game, Profile)`, `ProfileSet(Selected, Items)`, `profiles.json`. `profil.json` lama menjadi profil Default dan tidak dihapus.
- `ProfileKeeper`: `Select`, `Add`, `Rename`, `SetGame`, `Delete`, `Follow(nama proses)`. Tes: mulai, tutup, dua game, pilihan manual saat game jalan, hapus profil aktif, file rusak.

### Task 9: Halaman Profil

- Halaman `Profiles`, nama profil aktif di Home, Light, Controls, dan menu tray. Cek gambar dua bahasa.

### Task 10: Lebih sedikit scroll dan animasi

- Halaman muat di jendela biasa tanpa scroll ke bawah. Controls dibagi menjadi bagian yang digeser ke samping. Animasi singkat saat pindah halaman atau bagian, dan saat tombol ditekan. Animasi mati kalau animasi Windows dimatikan.

### Task 7: Bukti di hardware

- [ ] **Step 1:** Pasang, lalu uji bersama pemilik dan catat di `docs/hasil-tahap-3.md`:
  - Remap ✕ dan ○, getaran 0 dan 100, serta gyro dan touchpad menggerakkan kursor.
  - Mode PlayStation di satu game yang mendukung DS4: ikon PlayStation muncul dan input tidak dobel.
  - Mode Asli: DS4 terlihat. Kembali ke Xbox: tersembunyi lagi.
  - Efek lampu lewat Bluetooth saat main tidak menambah delay yang terasa.
- [ ] **Step 2:** Pemeriksaan akhir oleh reviewer baru, perbaiki temuannya, lalu commit `docs: record stage 3 results`.
