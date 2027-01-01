# Hasil tes tahap 1

DS4 v2 (PID 09CC), Windows 11, HidHide 1.4.181, ViGEmBus 1.21.442. Steam berjalan selama tes.

## Bluetooth (1 Januari 2027)

| Tes | Hasil |
|---|---|
| HidHide diatur tanpa admin | Lulus |
| DS4 asli tersembunyi dari program lain selama NyaPad jalan | Lulus |
| DS4 asli terlihat lagi setelah NyaPad ditutup (Ctrl+Break) | Lulus |
| Semua tombol (kecuali PS, tidak dites), L2/R2 0-255, kedua stik sampai tepi | Lulus |
| Getaran | Lulus |
| Lightbar | Awalnya tampak mati (SDL memberi biru sangat redup). Sekarang NyaPad menyetel biru terang |
| Waktu proses | Rata-rata sekitar 0,1 ms, maksimum 0,39 ms, di luar input pertama (20-34 ms, saat controller virtual dibuat) |

## USB (1 Januari 2027)

| Tes | Hasil |
|---|---|
| Kabel dicolok saat Bluetooth tersambung: pindah ke USB, controller Xbox tetap satu (slot sama) | Lulus |
| DS4 asli tersembunyi | Lulus |
| NyaPad dimatikan paksa, lalu `pulihkan` | Lulus |
| NyaPad dimatikan paksa, lalu dijalankan lagi | Lulus |
| Getaran lewat USB | Lulus |

## Di dalam game: Tekken 7 (1 Januari 2027)

| Tes | Hasil |
|---|---|
| Kontrol dan getaran, tanpa input dobel atau delay | Lulus |
| Kabel dicabut di dalam game, nyambung lagi lewat Bluetooth | Lulus, game tidak dibuka ulang |
| Waktu proses, sekitar 13 menit | Rata-rata 0,11 ms, maksimum 12,95 ms (sekali), 2.403 input |

Versi setelah perbaikan review: tombol, stik, dan getaran lewat Bluetooth lulus. Waktu proses tidak termasuk jeda baca sampai sekitar 1 ms.

## Belum dites

- Sesi 30 menit (terlama sejauh ini sekitar 13 menit)
- Sekiro
- Menutup lewat tombol X jendela konsol
- PC tidur lalu bangun lagi

## Diketahui

- PC dimatikan saat NyaPad jalan: DS4 bisa tetap tersembunyi sampai NyaPad atau `pulihkan` dijalankan. Dibereskan di tahap 2.
