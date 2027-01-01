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

Setelah tes ini, tiga temuan pemeriksa diperbaiki: gagal dibuka tidak lagi meninggalkan NyaPad yang tak terlihat, error memunculkan pemberitahuan, dan NyaPad tidak lagi bilang controller sudah kembali kalau pemulihannya gagal. Versi ini sudah dipasang dan dicoba: DS4 tersambung dan tersembunyi, berhenti dengan rapi, dan tetap terbuka walau `settings.json` sedang dikunci program lain (setup muncul lagi sekali, isi file tidak berubah). Pemberitahuan error dan pemulihan yang gagal hanya diuji lewat tes otomatis.

Catatan kecil yang ditunda:

- "Mulai lagi" tepat setelah mesin telat berhenti perlu diklik dua kali.
- Layar "Beres!" di setup bisa kembali ke langkah sebelumnya kalau controller putus.
- "Cek lagi" tidak memberi pesan kalau driver masih belum ada.
- Tautan atau folder yang gagal dibuka hanya dicatat di log.
- Jalan bersama Windows dari build lama terlihat mati, padahal masih jalan.
- `Pasang.ps1` tidak memeriksa apakah entri HidHide lama benar-benar terhapus.
- Registry dibaca terus selama halaman Pengaturan terbuka.

Permintaan pemilik untuk tahap 3: atur warna lampu DS4, dikerjakan paling dulu.
