# Panoramic Review

Web admin Blazor Server (.NET 10, MudBlazor 9, EF Core + SQL Server). Aplikasi ada di `PanoramicAdmin/`; bot WhatsApp di `PanoramicAdmin/WhatsAppBot/`.
Komunikasi dengan pemilik project memakai bahasa Indonesia.

## Menjalankan
Database SQL Server hanya dapat diakses dari jaringan kantor.

```bash
cd PanoramicAdmin
dotnet watch
```

Di tablet (Termux + Ubuntu proot, tanpa database):

```bash
export ASPNETCORE_ENVIRONMENT=Development   # tanpa ini CSS/JS MudBlazor gagal dimuat (error 500)
export DOTNET_GCHeapHardLimit=0x40000000
export DOTNET_USE_POLLING_FILE_WATCHER=1
dotnet watch run --urls http://localhost:5207
```

Di tablet, perubahan `.razor.css` perlu restart `dotnet watch` agar ikut terbangun.

## Desain (branch `perbaikan-ui`)
- Gaya shell dan Main Dashboard: `wwwroot/theme.css` (variabel `--pr-*`). Halaman baru memakai scoped CSS.
- Sidebar 240px, biru tua gradasi (`#1a477e` ke `#102d59`), logo PAMA ringkas, pencarian menu, teks menu selalu tampil (tidak diciutkan jadi ikon). Data menu: `Components/Layout/SidebarMenu.razor`.
- Menu utama memakai ikon outline (terisi dan kuning saat aktif), submenu memakai titik. Ikon berwarna terang.
- Warna: biru tua PAMA `#263c7f`, aksen kuning `#f7c400`.
- Pemilik lebih suka melihat contoh desain (HTML) dulu sebelum perubahan desain besar, dan ukuran font yang proporsional, tidak terlalu besar.
- Mode gelap baru didukung Main Dashboard dan Daily Agenda (`SupportsDarkMode` di `MainLayout.razor`).

## Main Dashboard
- Hanya menampilkan produk. Tiap kartu: 4 metrik YTD dan tombol dialog berisi 3 tautan yang dibuka di tab baru.
- Batas warna (`Models/ProductMetric.cs`):

| Metrik | Hijau | Merah |
|---|---|---|
| Feature Availability | > 90 | < 85 |
| Hardware Availability | > 95 | < 90 |
| Digital Compliance | > 90 | < 85 |
| Follow Up Index | = 100 | < 95 |

  Di antaranya kuning. Belum ada data tampil "–".

## Daily Agenda (`Components/Pages/Agenda/`)
Timeline; kolom Organizer, jam, jenis (Routine / Non Routine), nama, audience, lokasi; menu titik tiga untuk Edit dan Hapus. Non Routine paling penting (oranye), Routine biru tua.

### Calendar dan agenda berulang
- Halaman `/agenda/calendar` (`AgendaCalendar.razor`): tampilan Bulan dan Tahun; klik tanggal membuka Daily Agenda (`/agenda?date=yyyy-MM-dd`). Tab Daily Agenda | Calendar ada di `AgendaTabs.razor`.
- Agenda tunggal di `pano_agenda`. Agenda berulang gaya Outlook: template + aturan di `pano_agenda_series`, kejadian yang diubah/dihapus ("hanya agenda ini") di `pano_agenda_exception`. Kejadian dihitung saat dibaca (`AgendaRecurrence` di `Models/AgendaSeries.cs`), jadi "tanpa tanggal akhir" tidak membuat baris tak terbatas.
- Edit/Hapus agenda berulang menanyakan cakupan: hanya ini, ini dan seterusnya, atau semua. Alur dialog ada di `Services/AgendaEditor.cs`.
- Skrip tabel: `Database/Scripts/Create_AgendaSeries.sql` (harus dijalankan di database kantor).

### Master Agenda > Lokasi Meeting
- Halaman `/master-meeting-room` (`Components/Pages/Master/MasterMeetingRoom.razor`), tabel `pano_master_meeting_room` (No, Nama R. Meeting, Lokasi), tambah/edit lewat `MeetingRoomDialog`, hapus konfirmasi di baris. Skrip: `Database/Scripts/Create_MasterMeetingRoom.sql`.
- Tersambung ke form Daily Agenda: field Lokasi membuka popup `RoomPickerDialog` berisi kotak ruang yang dikelompokkan per Lokasi (ada pencarian). Nilai tersimpan "Nama - Lokasi"; tombol "Online / tautan" untuk isian bebas (mis. tautan rapat).

### Master Agenda > Master Organizer
- Halaman `/master-organizer` (`Components/Pages/Master/MasterOrganizer.razor`), tabel `pano_master_organizer` (No, Nama Organizer, Asal), tambah/edit lewat `OrganizerDialog`, hapus konfirmasi di baris. Skrip: `Database/Scripts/Create_MasterOrganizer.sql` (harus dijalankan di database kantor).
- Tersambung ke form Daily Agenda: field Organizer menampilkan daftar saran (nama + asal) dari tabel ini saat diklik/diketik, dan tetap boleh diisi nama lain di luar daftar. Yang tersimpan hanya nama.

### Master Agenda > Master Audience
- Sama bentuknya dengan Master Organizer: halaman `/master-audience` (`MasterAudience.razor`), tabel `pano_master_audience` (No, Nama Audience, Asal), `AudienceDialog`, `AudienceStore`. Skrip: `Database/Scripts/Create_MasterAudience.sql` (harus dijalankan di database kantor).
- Tersambung ke form Daily Agenda: field Audience (chip) menampilkan saran dari tabel ini, bisa dipilih atau diketik bebas lalu Enter/koma.

## Data sementara
- `Services/DummyProductMetrics.cs` dan `Services/DummyProductLinks.cs`: contoh, hanya tampil di Development.
- Agenda sudah tersimpan di database (`Services/AgendaStore.cs`); tidak lagi di memori.

## Belum dikerjakan
1. Tabel database Daily Agenda.
2. Tabel dan halaman admin untuk tautan dashboard (kolom: produk, judul, deskripsi, alamat, urutan, aktif; batasi alamat ke `http`, `https`, atau halaman internal).
3. Menyambungkan metrik produk ke data asli.
4. Menyamakan skala font Main Dashboard dengan Daily Agenda.
5. Merapikan Project Issue dan Virtual Office.
6. Memperbarui paket `System.Security.Cryptography.Pkcs` (peringatan keamanan saat build) dan `PanelClass` di `SmartRefuelingCurve.razor` (diganti `TabPanelsClass`).

Jangan commit `.env`, password, atau token.
