# Hasil Tahap 2

DS4 v2 lewat Bluetooth, Windows 11, 2027-01-01. NyaPad dipasang dengan `tools/Pasang.ps1`.

| Yang dites | Hasil |
|---|---|
| Setup dari awal, halaman Utama, tutup ke tray | Lulus, dicoba pemilik |
| NyaPad dibuka dua kali | Lulus, jendela yang sudah ada muncul |
| Restart PC saat NyaPad jalan | Lulus, mesin berhenti rapi dan tidak ada controller yang tertinggal |
| Jalan bersama Windows | Lulus, terbuka sekitar 30 detik setelah PC menyala |
| Sleep sekitar 14 detik lalu bangun | Lulus. DS4 ikut mati, lalu tombolnya terbaca lagi tanpa membuka ulang NyaPad. Log tidak mencatat putus-sambung. Sleep lama belum dicoba |
| Waktu proses | Rata-rata 0,14 ms dari 287 input |

Tes main 30 menit dihapus atas permintaan pemilik.

Setelah tes ini, tiga temuan pemeriksa diperbaiki: gagal dibuka tidak lagi meninggalkan NyaPad yang tak terlihat, error memunculkan pemberitahuan, dan NyaPad tidak lagi bilang controller sudah kembali kalau pemulihannya gagal. Versi dengan perbaikan ini belum dicoba di hardware.
