# CinemaTicket — Pemesanan Tiket Bioskop (Kursi Rebutan)

Aplikasi pemesanan tiket bioskop berbasis **ASP.NET Core Web API (.NET 8)**, **Blazor WebAssembly (.NET 8)**, dan **PostgreSQL** dengan penanganan anti double-booking (`SELECT ... FOR UPDATE` + Partial Unique Index) serta seat hold 10 menit.

## Prasyarat

- **.NET 8.0 SDK** (Backend & Frontend — tidak perlu Node.js)
- **PostgreSQL 16+** *(diuji di PostgreSQL 19)*
- **EF Core CLI** (`dotnet-ef` 8.x, untuk migrasi database)

## Cara Menjalankan Aplikasi

1. **Konfigurasi database & JWT** di `CinemaTicket.Api/appsettings.Development.json`:
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=localhost;Port=5432;Database=cinema_ticket;Username=postgres;Password=YOUR_PASSWORD"
     },
     "Jwt": {
       "SecretKey": "ganti-dengan-secret-key-minimal-32-karakter-acak",
       "Issuer": "CinemaTicket.Api",
       "Audience": "CinemaTicket.Client",
       "ExpiresMinutes": 120
     }
   }
   ```

2. **Migrasi database & seed data** (pastikan database `cinema_ticket` sudah dibuat):
   ```powershell
   dotnet ef database update --project CinemaTicket.Api
   psql -h localhost -U postgres -d cinema_ticket -f CinemaTicket.Api/Data/Seeder.sql
   & "C:\Program Files\PostgreSQL\19\bin\psql.exe" -h localhost -U postgres -d cinema_ticket -f CinemaTicket.
   ```
  

3. **Jalankan Backend API** (`http://localhost:5047/swagger`):
   ```powershell
   dotnet build CinemaTicket.sln      
   dotnet run --project CinemaTicket.Api
   ```

4. **Jalankan Frontend** di terminal terpisah (`http://localhost:5042`):
   ```powershell
   dotnet run --project CinemaTicket.Client
   ```

## Akun Demo (Seed Data)

| Role | Email | Password |
| :--- | :--- | :--- |
| **ADMIN** | `admin@bioskop.local` | `Admin123!` |
| **USER** | `penonton1@bioskop.local` | `User123!` |
| **USER** | `penonton2@bioskop.local` | `User123!` |

## Cara Menjalankan Test

Pastikan Backend API sedang berjalan di `http://localhost:5047`, lalu jalankan skrip uji concurrency (2 penonton memesan kursi yang sama secara bersamaan — ekspektasi: 1 berhasil `201`, 1 ditolak `409 Conflict`):

```powershell
powershell -ExecutionPolicy Bypass -File .\Script\test-concurrency.ps1
```

## Dokumentasi API

- **Swagger UI:** `http://localhost:5047/swagger`
  - Login lewat `POST /api/auth/login`, salin `data.token`, lalu klik tombol **Authorize** di kanan atas Swagger untuk menguji endpoint yang butuh JWT.
- **Detail Arsitektur, Flowchart, ERD, & Daftar Endpoint:** lihat [`Arsitektur dan Rencana Kerja ITAT-1.pdf`].
