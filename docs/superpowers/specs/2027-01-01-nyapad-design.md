# NyaPad: desain versi 1

Status: menunggu persetujuan. "NyaPad" nama sementara.
Tanda **[usulan]** = keputusan Claude yang belum dikonfirmasi pemilik.

## Tujuan

Aplikasi Windows pribadi yang membuat DualShock 4 enak dipakai di game PC. Simpel, bergaya Nya, dan dipegang sendiri.

Alasannya: DSX membatasi fitur di balik pembayaran, dan DS4Windows terasa kurang pas serta dianggap tidak terawat lagi.

## Target

Versi 1 selesai kalau:

1. Setup cukup sekali, dengan langkah sesedikit mungkin.
2. Setelah itu controller tinggal disambungkan (USB atau Bluetooth) dan langsung jalan.
3. Input tidak dobel di game.
4. Remap, deadzone, lightbar, getaran, serta gyro dan touchpad sebagai mouse berfungsi.
5. Profil berganti otomatis saat game tertentu dibuka.
6. Controller bisa putus dan nyambung lagi tanpa membuka ulang aplikasi. Di mode Xbox dan PlayStation, game juga tidak perlu dibuka ulang.
7. Tidak ada delay yang terasa dan stabil untuk sesi main berjam-jam.

## Bukan bagian versi 1

- Adaptive trigger (DS4 tidak punya hardware-nya) dan dukungan resmi DualSense
- Haptic dari suara
- Fitur ala XInputPlus yang menaruh DLL di folder game
- Akun, internet, telemetri, rilis publik

## Yang harus dihindari

- Layar penuh pengaturan seperti DS4Windows
- Mematikan program lain atau mengubah pengaturannya tanpa izin
- Controller tetap tersembunyi dari Windows setelah aplikasi ditutup atau crash
- Mengambil kode DSX

## Kondisi PC

- DS4 (PID 09CC) pernah tersambung lewat USB dan Bluetooth. DualSense milik teman, jadi tidak bisa dites rutin.
- ViGEmBus dan HidHide terpasang dan berjalan. .NET SDK 10 tersedia.
- DualSenseX otomatis jalan saat Windows menyala. DS4Windows juga ada.

## Pendekatan

| Pilihan | Untung | Rugi |
|---|---|---|
| A. Modifikasi DS4Windows | Fitur lengkap sejak awal | Kode besar dan lama, sulit dibuat simpel |
| B. Semua dari nol | Kontrol penuh atas data mentah | Protokol USB dan Bluetooth, kalibrasi, dan controller tiruan diurus sendiri |
| **C. Aplikasi baru + SDL (dipilih)** | Lebih sedikit kode, pembacaan controller dirawat komunitas | Bergantung pada SDL dan terbatas pada fiturnya |

## Cara kerja

```
DS4 -> SDL -> Profil (remap, deadzone, gyro) -> Output: Xbox / PlayStation / mouse
 ^                                                  |
 +------------- getaran, lightbar <-----------------+
```

Bagian-bagiannya, dengan tugas terpisah:

- **Pembaca controller** (SDL 3): sambung/putus, tombol, stik, gyro, touchpad, baterai, getaran, lightbar. Ada di belakang antarmuka sendiri supaya bisa diganti tanpa menyentuh bagian lain.
- **Mesin profil**: fungsi murni dari input ke output. Tidak menyentuh hardware, jadi bisa dites otomatis.
- **Output virtual** (ViGEmBus): controller Xbox 360 atau DS4 virtual. Juga di belakang antarmuka, karena ViGEmBus sudah tidak dikembangkan.
- **Penyembunyi** (HidHide): menyembunyikan DS4 asli dari game, tapi tidak dari NyaPad.
- **Pemantau game**: mengenali game yang berjalan dari nama file exe.
- **Aplikasi**: jendela, tray, setup.

NyaPad harus mengabaikan controller virtual buatannya sendiri supaya input tidak berputar.

## Mode output (per profil)

| Mode | Perilaku |
|---|---|
| **Xbox** (bawaan) | Controller Xbox 360 virtual, DS4 asli disembunyikan |
| **PlayStation** | DS4 virtual, DS4 asli disembunyikan. Remap dan deadzone tetap berlaku |
| **Asli** | Tanpa controller virtual, DS4 asli ditampilkan, NyaPad melepas controller. Remap, lightbar, dan fitur lain tidak berlaku |

- Mode PlayStation di versi 1 mencakup tombol, stik, trigger, dan getaran. Gyro dan touchpad ke game dicoba, tapi bukan syarat selesai.
- Saat mode berganti ketika game berjalan, tampilkan pesan bahwa game mungkin perlu dibuka ulang.

## Setup pertama

1. **Driver**: cek ViGEmBus dan HidHide. Kalau tidak ada, tampilkan tombol ke installer resminya.
2. **Controller**: colok USB, atau panduan pairing (tahan SHARE + PS sampai lampu berkedip cepat).
3. **Bentrokan**: beri tahu kalau DS4Windows, DSX, atau Steam Input mungkin ikut membaca controller, beserta cara mengatasinya. Tidak ada yang dimatikan otomatis.
4. **Tes tombol**: layar live, lalu selesai.

Setup bisa diulang dari Pengaturan.

## Tampilan

- **Utama**: Nya, status sambungan, baterai, profil aktif, mode output, tampilan tombol live.
- **Profil**: daftar profil dan game yang memakainya. Satu profil bawaan.
- **Edit profil**: mode, remap, lightbar, getaran, gyro/touchpad. Deadzone dan kurva stik ada di bagian "Lanjutan".
- **Pengaturan**: jalan bersama Windows, ulangi setup, pulihkan controller, log.

Menutup jendela membuatnya tetap di tray. Keluar lewat menu tray. Gaya visual mengikuti Nyanitor. Teks aplikasi berbahasa Inggris, dengan pilihan bahasa Indonesia di Pengaturan (permintaan pemilik, 2027-01-01). Kode dan log berbahasa Inggris.

## Kalau ada masalah

- **Keluar normal**: DS4 asli ditampilkan kembali dan controller virtual dilepas.
- **Crash**: saat dibuka lagi, NyaPad membereskan sisa penyembunyian. Tombol "Pulihkan controller" melakukan hal yang sama secara manual.
- **Controller putus**: semua tombol langsung dilepas supaya tidak ada yang tersangkut. Controller virtual dipertahankan sebentar (**[usulan]** 60 detik) supaya game tidak kehilangannya.
- **Driver hilang**: tampilkan penjelasan dan arahkan ke setup.
- **Profil rusak**: pakai profil bawaan dan simpan file lama sebagai cadangan.

## Batasan yang diketahui

- Mouse dari gyro/touchpad tidak berfungsi di jendela yang berjalan sebagai admin, kecuali NyaPad juga.
- Sebagian anti-cheat bisa menolak controller virtual. NyaPad tidak mencoba mengakalinya.
- Dukungan DS4 berbeda di tiap game.

## Teknis

- C#, .NET 10, WPF, seperti Nyanitor. Paket luar sesedikit mungkin. Komponen tampilan Nyanitor disalin seperlunya, bukan dibagi antarproyek.
- Profil berupa file JSON di `%APPDATA%\NyaPad`, ditulis lewat file sementara lalu diganti.
- Berjalan tanpa admin. Yang harus dibuktikan di tahap 1: apakah mengatur HidHide butuh admin. Kalau ya, izin diminta saat setup saja.
- **[usulan]** Tambahan waktu proses rata-rata di bawah 2 ms per input, diukur di dalam aplikasi.

## Tahapan

1. **Inti**: program kecil tanpa tampilan. DS4 terbaca sebagai Xbox, DS4 asli tersembunyi, bisa dipakai main lewat USB dan Bluetooth. Tahap ini membuktikan SDL, ViGEmBus, dan HidHide bisa jalan bersama sebelum yang lain dibangun.
2. **Aplikasi**: jendela utama, tray, setup, pemulihan.
3. **Pengaturan**: remap, deadzone, lightbar, getaran, gyro, touchpad, mode PlayStation dan Asli.
4. **Profil per game**: ganti otomatis.

## Pengujian

- Otomatis: mesin profil, penyimpanan profil, pemilihan profil per game.
- Dengan DS4 asli, lewat USB dan Bluetooth: sambung/putus, input dobel, getaran, pemulihan setelah crash.
- Main sungguhan di beberapa game terpasang, misalnya Tekken 7 dan Sekiro, termasuk satu sesi panjang.
