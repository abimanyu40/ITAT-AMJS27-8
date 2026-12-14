# Dokumen Arsitektur Sistem — Tema A: Tiket Bioskop (Kursi Rebutan)

**Dokumen Spesifikasi & Arsitektur Teknis (PRD)**  
**Project Seleksi IT Architecture & Technology (IT AT)**

---

## 1. Ringkasan Sistem & Ruang Lingkup

### 1.1 Latar Belakang Masalah
Saat film populer baru rilis, ribuan penonton membuka aplikasi secara bersamaan untuk berebut kursi terbaik pada jadwal tayang yang sama. Masalah paling kritis di dunia nyata adalah **race condition** ketika dua atau lebih penonton memilih kursi yang sama pada detik yang sama. Jika tidak ditangani dengan mekanisme concurrency control yang tepat, sistem dapat menghasilkan **double booking** (satu kursi terjual ke lebih dari satu orang).

### 1.2 Peran Pengguna & Fitur Wajib
Sistem memiliki dua peran utama dengan pembatasan akses berbasis role (*Role-Based Access Control*):

1. **Admin (`ADMIN`)**
   - Mengelola data film (*CRUD Movies*).
   - Mengelola data studio beserta konfigurasi layout kursi (*CRUD Studios & Seats*).
   - Mengelola jadwal tayang film (*CRUD Showtimes*).
   - Tidak ada akses bagi `USER` biasa ke endpoint admin (ditolak dengan `403 Forbidden`).

2. **Penonton (`USER`)**
   - Melihat daftar film dan jadwal tayang yang tersedia.
   - Melihat denah kursi per jadwal tayang beserta status real-time (`AVAILABLE`, `HELD`, `BOOKED`).
   - Memilih satu atau beberapa kursi lalu melakukan pemesanan (*hold* 10 menit) dan pembayaran.
   - Melihat daftar tiket miliknya setelah pembayaran berhasil.

### 1.3 Ringkasan Kasus Khusus (Core Challenge)
- **Concurrency / Double Booking Prevention:** Ketika Penonton A dan Penonton B menekan tombol pesan untuk kursi yang sama pada detik yang sama, **hanya satu** yang boleh berhasil mengamankan kursi tersebut. Penonton lainnya harus menerima pesan error yang jelas (`409 Conflict`: *"Kursi sudah diambil oleh penonton lain"*).
- **Seat Hold 10 Menit & Auto-Release:** Kursi yang berhasil dipilih ditahan selama **10 menit** (`PENDING`). Jika pembayaran tidak diselesaikan sebelum batas waktu habis, status pemesanan berubah menjadi `EXPIRED` dan kursi otomatis kembali tersedia (`AVAILABLE`) untuk penonton lain.

---

## 2. Flowchart Kasus Khusus (2 Penonton Memilih Kursi yang Sama Bersamaan)

### 2.1 Flowchart Alur Penanganan Kasus Khusus

```mermaid
flowchart TD
    Start(["Penonton A dan Penonton B memilih Kursi C5 pada jadwal yang sama"]) --> Click["Keduanya menekan tombol Pesan pada detik yang sama"]
    Click --> ReqA["Request A: POST /api/bookings (Kursi C5)"]
    Click --> ReqB["Request B: POST /api/bookings (Kursi C5)"]

    ReqA --> TxA["Mulai DB Transaction (A)"]
    ReqB --> TxB["Mulai DB Transaction (B)"]

    TxA --> LockA["SELECT ... FROM seats WHERE id = C5 FOR UPDATE"]
    TxB --> LockB["SELECT ... FROM seats WHERE id = C5 FOR UPDATE"]

    LockA -->|"Request A mendapat row lock lebih dulu"| ExpCheckA["Release booking HELD pada C5 yang sudah lewat 10 menit"]
    LockB -->|"Request B tertahan menunggu lock A dilepas"| WaitB["Menunggu Transaction A selesai (COMMIT / ROLLBACK)"]

    ExpCheckA --> CekA{"Apakah ada booking_seats aktif (HELD / BOOKED) pada C5?"}
    CekA -->|"Tidak ada (AVAILABLE)"| InsertA["Buat bookings (status PENDING, expires_at = NOW + 10 menit) dan booking_seats (status HELD)"]
    InsertA --> CommitA["COMMIT Transaction A dan lepas lock"]
    CommitA --> ResA["Balas 201 Created ke Penonton A: Kursi ditahan 10 menit"]

    CommitA -->|"Lock dilepas"| WaitB
    WaitB --> ExpCheckB["Request B melanjutkan: cek expired hold pada C5"]
    ExpCheckB --> CekB{"Apakah ada booking_seats aktif (HELD / BOOKED) pada C5?"}
    CekB -->|"Ya, status HELD milik Penonton A"| RollbackB["ROLLBACK Transaction B"]
    RollbackB --> ResB["Balas 409 Conflict ke Penonton B: Kursi sudah diambil"]
    ResB --> RefreshB["Frontend Penonton B tampilkan error dan auto-refresh denah kursi"]

    ResA --> Timer{"Apakah Penonton A membayar dalam 10 menit?"}
    Timer -->|"Ya, POST /api/bookings/:id/pay sebelum expires_at"| PayTx["DB Transaction: Ubah bookings ke CONFIRMED, booking_seats ke BOOKED, terbitkan tickets"]
    PayTx --> ResPay["Balas 200 OK: Tiket terbit"]

    Timer -->|"Tidak, lewat dari 10 menit"| Expire["Status bookings menjadi EXPIRED dan booking_seats menjadi RELEASED (via Lazy Check atau Cron Job)"]
    Expire --> Available["Kursi C5 otomatis tersedia kembali (AVAILABLE)"]
```

### 2.2 Sequence Diagram Concurrency & Locking (Kronologis)

```mermaid
sequenceDiagram
    autonumber
    actor A as Penonton A
    actor B as Penonton B
    participant API as Backend REST API
    participant DB as PostgreSQL

    par Request Bersamaan di Detik yang Sama
        A->>API: POST /api/bookings (showtimeId=1, seatIds=[C5])
        B->>API: POST /api/bookings (showtimeId=1, seatIds=[C5])
    end

    API->>DB: [Tx A] BEGIN + SELECT id FROM seats WHERE id IN (C5) ORDER BY id FOR UPDATE
    API->>DB: [Tx B] BEGIN + SELECT id FROM seats WHERE id IN (C5) ORDER BY id FOR UPDATE
    Note over DB: Row lock kursi C5 dipegang oleh Tx A. Tx B otomatis mengantre.

    API->>DB: [Tx A] Update expired holds (expires_at < NOW()) menjadi RELEASED
    API->>DB: [Tx A] Cek booking_seats aktif untuk (showtimeId=1, seatId=C5)
    DB-->>API: [Tx A] Kosong (kursi AVAILABLE)
    API->>DB: [Tx A] INSERT bookings (PENDING, expires_at=+10m) & booking_seats (HELD)
    API->>DB: [Tx A] COMMIT
    DB-->>API: [Tx A] Sukses & row lock dilepas
    API-->>A: 201 Created (bookingId, expiresAt, countdown 10 menit)

    Note over DB: Tx B memperoleh row lock kursi C5 setelah Tx A COMMIT
    API->>DB: [Tx B] Cek booking_seats aktif untuk (showtimeId=1, seatId=C5)
    DB-->>API: [Tx B] Ditemukan record HELD milik Penonton A
    API->>DB: [Tx B] ROLLBACK
    API-->>B: 409 Conflict ("Kursi C5 sudah dipilih oleh penonton lain")

    Note over A,DB: Skenario Lanjutan dalam 10 Menit
    alt Penonton A bayar sebelum expires_at
        A->>API: POST /api/bookings/{bookingId}/pay
        API->>DB: BEGIN + Lock booking -> Update CONFIRMED & BOOKED -> INSERT tickets -> COMMIT
        API-->>A: 200 OK (Tiket berhasil diterbitkan)
    else Melewati batas 10 menit
        API->>DB: Lazy Expiration / Cron Job mengubah PENDING -> EXPIRED & HELD -> RELEASED
        Note over DB: Kursi C5 kembali AVAILABLE untuk penonton lain
    end
```

---

## 3. Diagram Arsitektur & Alur Keseluruhan Aplikasi

### 3.1 Diagram Arsitektur Sistem

```mermaid
flowchart LR
    User["Penonton / Admin (Web Browser)"] -->|"HTTPS / JSON"| FE["Frontend SPA (Blazor WebAssembly - .NET 8)"]
    FE -->|"REST API + JWT Bearer Token"| API["Backend API (ASP.NET Core Web API - .NET 8)"]

    subgraph Backend_Layer["Backend Modular Layers"]
        MW["Auth & RBAC (JWT + Authorize Roles + Validasi DTO)"]
        AdminSvc["Admin Service (Movies, Studios, Showtimes)"]
        BookingSvc["Booking & Concurrency Service (Row Lock + Hold 10 Menit)"]
        TicketSvc["Payment Simulation & Ticket Service"]
        Cron["BackgroundService (Expire Hold tiap 1 menit)"]
        MW --> AdminSvc
        MW --> BookingSvc
        MW --> TicketSvc
    end

    API --> MW
    AdminSvc -->|"SQL Read/Write"| DB[("PostgreSQL (ACID + Row Lock + Partial Unique Index)")]
    BookingSvc -->|"Transaction + FOR UPDATE"| DB
    TicketSvc -->|"Transaction"| DB
    Cron -->|"Periodic Cleanup"| DB
```

### 3.2 Flowchart Alur Keseluruhan Aplikasi

```mermaid
flowchart TD
    Landing(["User membuka Aplikasi Web"]) --> AuthCheck{"Sudah Login?"}
    AuthCheck -->|"Belum"| LoginPage["Halaman Login / Register"]
    LoginPage --> SubmitAuth["POST /api/auth/login atau /register"]
    SubmitAuth --> AuthValid{"Kredensial Valid?"}
    AuthValid -->|"Tidak"| ErrLogin["Tampilkan pesan error validasi"]
    AuthValid -->|"Ya"| RoleCheck{"Cek Role dari JWT"}

    AuthCheck -->|"Sudah"| RoleCheck

    RoleCheck -->|"ADMIN"| AdminDash["Dashboard Admin"]
    AdminDash --> AdminMenu{"Pilih Menu Admin"}
    AdminMenu -->|"Kelola Film"| CrudMovie["CRUD Film (POST/PUT/DELETE /api/admin/movies)"]
    AdminMenu -->|"Kelola Studio"| CrudStudio["CRUD Studio & Auto-Generate Kursi (/api/admin/studios)"]
    AdminMenu -->|"Kelola Jadwal"| CrudShowtime["CRUD Jadwal Tayang (/api/admin/showtimes)"]

    RoleCheck -->|"USER (Penonton)"| UserHome["Halaman Daftar Film & Jadwal Tayang"]
    UserHome --> PilihJadwal["Pilih Film & Jadwal Tayang"]
    PilihJadwal --> DenahKursi["Lihat Denah Kursi (GET /api/showtimes/:id/seats)"]
    DenahKursi --> PilihKursi["Pilih Kursi AVAILABLE lalu klik Pesan"]
    PilihKursi --> PostBooking["POST /api/bookings (Hold 10 Menit)"]
    PostBooking --> CekBentrok{"Sukses 201 atau Bentrok 409?"}
    CekBentrok -->|"409 Conflict"| ShowErr["Tampilkan pesan Kursi sudah diambil + Refresh Denah"]
    ShowErr --> DenahKursi
    CekBentrok -->|"201 Created"| Checkout["Halaman Pembayaran + Countdown Timer 10 Menit"]
    Checkout --> AksiBayar{"Aksi Penonton"}
    AksiBayar -->|"Batalkan"| CancelReq["POST /api/bookings/:id/cancel -> Kursi RELEASED"]
    AksiBayar -->|"Bayar"| PayReq["POST /api/bookings/:id/pay"]
    PayReq --> CekExp{"Masih dalam 10 menit?"}
    CekExp -->|"Sudah Expired (410 Gone)"| ShowExp["Tampilkan Waktu Pemesanan Habis"]
    ShowExp --> DenahKursi
    CekExp -->|"Valid (200 OK)"| TiketSaya["Halaman Tiket Saya (GET /api/tickets/my)"]
```

---

## 4. Desain Data (ERD PostgreSQL)

### 4.1 Entity Relationship Diagram (ERD)

```mermaid
erDiagram
    USERS ||--o{ BOOKINGS : "membuat"
    MOVIES ||--o{ SHOWTIMES : "memiliki"
    STUDIOS ||--o{ SEATS : "memiliki"
    STUDIOS ||--o{ SHOWTIMES : "menayangkan"
    SHOWTIMES ||--o{ BOOKINGS : "menerima"
    SHOWTIMES ||--o{ BOOKING_SEATS : "mengalokasikan"
    BOOKINGS ||--|{ BOOKING_SEATS : "berisi"
    SEATS ||--o{ BOOKING_SEATS : "dipesan_pada"
    BOOKINGS ||--o{ TICKETS : "menghasilkan"

    USERS {
        uuid id PK
        varchar username UK
        varchar email UK
        varchar pass_hash
        varchar role "ADMIN | USER"
        timestamptz created_at
    }

    MOVIES {
        uuid id PK
        varchar title
        text description
        int duration_minutes
        varchar genre
        text poster_url
        timestamptz created_at
    }

    STUDIOS {
        uuid id PK
        varchar name
        int total_rows
        int seats_per_row
        timestamptz created_at
    }

    SEATS {
        uuid id PK
        uuid studio_id FK
        varchar row_label "A, B, C..."
        int seat_number "1, 2, 3..."
        varchar seat_code "A1, B4, C5"
        timestamptz created_at
    }

    SHOWTIMES {
        uuid id PK
        uuid movie_id FK
        uuid studio_id FK
        timestamptz start_time
        timestamptz end_time
        int price
        timestamptz created_at
    }

    BOOKINGS {
        uuid id PK
        uuid user_id FK
        uuid showtime_id FK
        varchar status "PENDING | CONFIRMED | EXPIRED | CANCELLED"
        int total_price
        timestamptz expires_at
        timestamptz paid_at
        timestamptz created_at
    }

    BOOKING_SEATS {
        uuid id PK
        uuid booking_id FK
        uuid showtime_id FK
        uuid seat_id FK
        varchar status "HELD | BOOKED | RELEASED"
        timestamptz created_at
    }

    TICKETS {
        uuid id PK
        uuid booking_id FK
        varchar ticket_code UK
        timestamptz issued_at
    }
```

### 4.2 Constraint & Index Kritis Database
1. **Partial Unique Index Anti Double-Booking (`booking_seats`):**
   ```sql
   CREATE UNIQUE INDEX uq_active_showtime_seat
   ON booking_seats (showtime_id, seat_id)
   WHERE status IN ('HELD', 'BOOKED');
   ```
   Index ini menjamin pada level engine PostgreSQL bahwa satu pasangan `(showtime_id, seat_id)` tidak pernah bisa memiliki lebih dari satu baris berstatus `HELD` atau `BOOKED` pada saat yang bersamaan. Namun ketika booking kadaluarsa atau dibatalkan, status berubah menjadi `RELEASED` sehingga kursi yang sama dapat dipesan kembali di masa depan tanpa menghapus riwayat transaksi.
2. **Unique Seat per Studio (`seats`) & Unique User/Ticket:** `UNIQUE (studio_id, row_label, seat_number)` pada `seats`, `UNIQUE (email)` & `UNIQUE (username)` pada `users`, serta `UNIQUE (ticket_code)` pada `tickets`.
3. **Index Pencarian Expired Hold (`bookings`):** `CREATE INDEX idx_bookings_pending_expires ON bookings (expires_at) WHERE status = 'PENDING';` agar cleanup query berjalan cepat.
4. **Prevent Studio Overlap (`showtimes`):** Validasi jadwal studio agar dua film tidak bertabrakan pada rentang `start_time` dan `end_time` di `studio_id` yang sama.

### 4.3 Seed Data Awal (`CinemaTicket.Api/Data/Seeder.sql`)
Sesuai ketentuan tugas, migration (`dotnet ef`) menyiapkan struktur 8 tabel dan script SQL idempotent (`CinemaTicket.Api/Data/Seeder.sql` dengan ekstensi `pgcrypto` `crypt(..., gen_salt('bf', 11))` dan `ON CONFLICT DO NOTHING`) mengisi data awal:
- **1 Akun Admin:** `admin` / `admin@bioskop.local` (role `ADMIN`).
- **2 Akun Penonton:** `penonton1` / `penonton1@bioskop.local` dan `penonton2` / `penonton2@bioskop.local` (role `USER`) untuk demo & uji kursi rebutan.
- **Data Contoh:** 2 Film (*Interstellar*, *The Dark Knight*), 2 Studio (`Studio 1` dengan 5 baris x 8 kursi = 40 kursi `A1..E8`, `Studio 2` dengan 6 baris x 10 kursi = 60 kursi `A1..F10` yang di-generate via `generate_series`), dan 2 jadwal tayang aktif.

---

## 5. Daftar Endpoint API (REST API JSON)

Semua endpoint mengembalikan format JSON terstandar (`{ success, data, message }` atau `{ success: false, error: { code, message } }`). Endpoint terproteksi wajib menyertakan header `Authorization: Bearer <JWT>`.

### 5.1 Autentikasi & Profil
| Method | Endpoint | Akses | Deskripsi | Status Code |
| :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Public | Registrasi akun penonton (`USER`) baru | `201`, `400`, `409` |
| `POST` | `/api/auth/login` | Public | Login dan mendapatkan JWT token beserta role | `200`, `401` |
| `GET` | `/api/auth/me` | `USER`, `ADMIN` | Mengambil profil pengguna yang sedang login | `200`, `401` |

### 5.2 Endpoint Admin (`ADMIN` Only)
*Jika pengguna ber-role `USER` memanggil endpoint di grup ini, middleware RBAC langsung menolak dengan `403 Forbidden`.*

| Method | Endpoint | Akses | Deskripsi | Status Code |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/admin/movies` | `ADMIN` | Mengambil daftar seluruh film | `200`, `403` |
| `POST` | `/api/admin/movies` | `ADMIN` | Menambah film baru | `201`, `400`, `403` |
| `PUT` | `/api/admin/movies/:id` | `ADMIN` | Memperbarui data film | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/admin/movies/:id` | `ADMIN` | Menghapus film | `200`, `403`, `404`, `409` |
| `GET` | `/api/admin/studios` | `ADMIN` | Mengambil daftar seluruh studio beserta total kursi | `200`, `403` |
| `POST` | `/api/admin/studios` | `ADMIN` | Membuat studio & auto-generate kursi (`A1..`) | `201`, `400`, `403`, `409` |
| `PUT` | `/api/admin/studios/:id` | `ADMIN` | Memperbarui nama/konfigurasi studio | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/admin/studios/:id` | `ADMIN` | Menghapus studio | `200`, `403`, `404`, `409` |
| `GET` | `/api/admin/showtimes` | `ADMIN` | Mengambil daftar seluruh jadwal tayang | `200`, `403` |
| `POST` | `/api/admin/showtimes` | `ADMIN` | Membuat jadwal tayang film di studio | `201`, `400`, `403`, `409` |
| `PUT` | `/api/admin/showtimes/:id` | `ADMIN` | Memperbarui jadwal tayang | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/admin/showtimes/:id` | `ADMIN` | Menghapus jadwal tayang | `200`, `403`, `404`, `409` |

### 5.3 Endpoint Penonton (Jadwal, Kursi, Pemesanan, Tiket)
| Method | Endpoint | Akses | Deskripsi | Status Code |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/movies` | Public / Auth | Daftar seluruh film | `200` |
| `GET` | `/api/movies/:id` | Public / Auth | Detail film beserta jadwal tayangnya | `200`, `404` |
| `GET` | `/api/showtimes` | Public / Auth | Daftar jadwal tayang (filter `movieId` / tanggal) | `200` |
| `GET` | `/api/showtimes/:id/seats` | `USER`, `ADMIN` | Denah kursi jadwal tayang + status (`AVAILABLE`, `HELD`, `BOOKED`) | `200`, `404` |
| `POST` | `/api/bookings` | `USER`, `ADMIN` | Memesan & menahan kursi selama 10 menit (titik kritis concurrency) | `201`, `400`, `404`, `409` |
| `GET` | `/api/bookings/:id` | Owner / `ADMIN` | Detail status booking & sisa waktu hold | `200`, `403`, `404` |
| `POST` | `/api/bookings/:id/pay` | Owner | Membayar booking `PENDING` menjadi `CONFIRMED` & menerbitkan tiket | `200`, `400`, `403`, `404`, `410` |
| `POST` | `/api/bookings/:id/cancel` | Owner | Membatalkan booking `PENDING` dan melepas kursi | `200`, `400`, `403`, `404` |
| `GET` | `/api/tickets/my` | `USER`, `ADMIN` | Daftar seluruh tiket milik user yang login | `200`, `401` |
| `GET` | `/api/tickets/:id` | Owner / `ADMIN` | Detail tiket (kode tiket, film, studio, kursi, waktu tayang) | `200`, `403`, `404` |

### 5.4 Contoh Payload Kasus Khusus (`POST /api/bookings`)

**Request:**
```json
{
  "showtimeId": "6b8e3d80-2a7e-4e92-8b9f-7b2a9d114001",
  "seatIds": ["d45f12c0-1122-4455-99aa-112233445566"]
}
```

**Response Sukses (`201 Created` — Penonton Pertama):**
```json
{
  "success": true,
  "message": "Kursi berhasil ditahan selama 10 menit. Segera selesaikan pembayaran.",
  "data": {
    "bookingId": "9f11c3a4-8812-4c9a-9012-abcdef123456",
    "showtimeId": "6b8e3d80-2a7e-4e92-8b9f-7b2a9d114001",
    "movieTitle": "Interstellar",
    "studioName": "Studio 1",
    "startTime": "2026-12-01T13:00:00.000Z",
    "status": "PENDING",
    "totalPrice": 50000,
    "expiresAt": "2026-12-01T12:10:00.000Z",
    "paidAt": null,
    "seats": ["C5"]
  }
}
```

**Response Bentrok (`409 Conflict` — Penonton Kedua di Detik yang Sama):**
```json
{
  "success": false,
  "error": {
    "code": "SEAT_ALREADY_TAKEN",
    "message": "Kursi C5 sudah diambil oleh penonton lain. Silakan pilih kursi yang tersedia."
  }
}
```

---

## 6. Tech Stack & Alasan Pemilihan

Seluruh aplikasi dibangun dalam **satu ekosistem C# (.NET 8) + PostgreSQL**, dengan **1 teknologi pasti per bagian** yang rapi dan mudah dipelajari:

| Bagian | Teknologi Pilihan | Alasan Pemilihan (Satu Bahasa C#, Rapi, & Tepat Sasaran) |
| :--- | :--- | :--- |
| **Frontend** | **Blazor WebAssembly (.NET 8)** | Memakai bahasa C# yang sama dengan backend (bisa berbagi class DTO/model tanpa harus berpindah ke JavaScript). Berjalan sebagai aplikasi SPA terpisah di browser yang berkomunikasi ke backend via REST API (`HttpClient` + JSON), serta mudah membangun grid denah kursi dan countdown timer 10 menit. |
| **Backend** | **ASP.NET Core Web API (.NET 8)** | C# *strongly-typed* meminimalkan bug tipe data, performa tinggi untuk menangani banyak request bersamaan, dan fitur penting sudah bawaan: RBAC tinggal pakai atribut `[Authorize(Roles = "ADMIN")]`, validasi DTO otomatis, serta `BackgroundService` bawaan untuk membersihkan kursi kadaluarsa 10 menit. |
| **Database** | **PostgreSQL 19** | Wajib dipilih untuk kasus kursi rebutan karena mendukung transaksi **ACID**, **Row-Level Locking (`SELECT ... FOR UPDATE`)**, dan **Partial Unique Index** sehingga anti double-booking langsung terjamin di level database. |
| **Akses Database** | **EF Core (`Npgsql`)** | Memudahkan pembuatan tabel (Migration lewat `CinemaDbContext` & `dotnet ef`), mendukung eksekusi raw SQL `SELECT ... FOR UPDATE` secara eksplisit di dalam `BeginTransactionAsync()`, dan dilengkapi script SQL `Data/Seeder.sql` (`pgcrypto`) untuk seed data awal secara idempotent. |
| **Autentikasi** | **JWT Bearer + `BCrypt.Net`** | Standar simpel bawaan ASP.NET Core untuk autentikasi berbasis role (`ADMIN` & `USER`) dan enkripsi password agar aman. |
| **Testing** | **Script Uji Concurrency (`Script/test-concurrency.ps1`)** | Mengirim 2 HTTP request paralel secara bersamaan langsung ke Backend API dan PostgreSQL nyata tanpa project test terpisah — ringkas, realistis, dan mudah dijalankan ulang oleh panitia untuk membuktikan kasus khusus kursi rebutan. |
| **Dokumentasi API** | **Swagger (Swashbuckle)** | Sudah menjadi bawaan template ASP.NET Core Web API, langsung menghasilkan UI interaktif sehingga endpoint mudah diuji oleh panitia tanpa perlu setup alat tambahan. |

---

## 7. Cara Menyelesaikan Kasus Khusus & Pembuktian

### 7.1 Solusi 3 Lapis (*Defense in Depth*)

Untuk memastikan tidak ada celah *race condition* dan mekanisme penahanan 10 menit berjalan akurat, sistem menggunakan 3 lapis pengamanan:

1. **Lapis 1 — Pessimistic Row-Level Locking (`SELECT ... FOR UPDATE`) & Pencegahan Deadlock:**
   - Setiap request `POST /api/bookings` dibuka dalam satu **DB Transaction**.
   - Sebelum membaca status pemesanan, backend mengunci baris kursi di tabel `seats` menggunakan:
     ```sql
     SELECT id FROM seats
     WHERE id = ANY($1::uuid[]) AND studio_id = $2
     ORDER BY id ASC
     FOR UPDATE;
     ```
   - **Mengapa `ORDER BY id ASC`?** Jika Penonton A memesan kursi `[C5, C6]` dan Penonton B memesan `[C6, C5]` secara bersamaan, pengurutan ID kursi memaksa keduanya mengunci `C5` terlebih dahulu baru `C6`. Dengan urutan kunci yang seragam, potensi **deadlock** antar transaksi tereliminasi.
   - Request kedua akan mengantre pada level baris kursi tersebut saja (tidak mengunci seluruh tabel, sehingga penonton di kursi atau jadwal lain tidak terganggu).

2. **Lapis 2 — Database Partial Unique Index (`uq_active_showtime_seat`):**
   - Sebagai jaring pengaman terakhir jika terjadi anomali atau bug di kode aplikasi, constraint `UNIQUE (showtime_id, seat_id) WHERE status IN ('HELD', 'BOOKED')` pada tabel `booking_seats` akan memaksa PostgreSQL menolak insert ganda dengan error `23505 (unique_violation)`, yang oleh backend dipetakan menjadi `409 Conflict`.

3. **Lapis 3 — Hybrid Seat Hold 10 Menit (Lazy Expiration + Background Cleanup):**
   - **Lazy Expiration (Real-Time Accuracy):** Setiap kali endpoint denah kursi (`GET /api/showtimes/:id/seats`) atau endpoint booking (`POST /api/bookings`) dijalankan, backend terlebih dahulu menandai booking `PENDING` milik kursi terkait yang `expires_at <= NOW()` menjadi `EXPIRED` dan `booking_seats` menjadi `RELEASED`. Hasilnya, tepat pada detik ke-601, kursi langsung dapat dipesan tanpa menunggu cron job berjalan.
   - **Background Cleanup Job:** Scheduler berjalan tiap 1 menit untuk membersihkan booking kadaluarsa yang tidak tersentuh oleh request user agar data tetap rapi.
   - **Validasi Pembayaran:** Saat `POST /api/bookings/:id/pay` dipanggil, transaksi mengunci baris booking dan memverifikasi `status === 'PENDING'` dan `expires_at > NOW()`. Jika sudah melewati 10 menit, backend mengubah statusnya menjadi `EXPIRED`, melepas kursi, dan mengembalikan `410 Gone` (*"Waktu pemesanan 10 menit telah habis"*).

### 7.2 Cara Membuktikan Solusi Benar (Script Uji Concurrency)
Untuk membuktikan solusi bekerja sesuai syarat soal terhadap Backend API dan PostgreSQL nyata, disiapkan **Script Uji Concurrency (`Script/test-concurrency.ps1`)**:
1. Pastikan jadwal tayang dari seed data tersedia dengan kursi target (misal `C5`) dalam status `AVAILABLE`.
2. Script melakukan login sebagai `penonton1@bioskop.local` dan `penonton2@bioskop.local` untuk mendapatkan 2 token JWT berbeda.
3. Eksekusi dua HTTP request `POST /api/bookings` secara **simultan/paralel** (`Start-Job` / async parallel requests) untuk `showtime_id` dan `seat_id` (`C5`) yang sama.
4. **Verifikasi yang wajib lolos:**
   - Tepat **1** response mengembalikan status `201 Created`.
   - Tepat **1** response mengembalikan status `409 Conflict` dengan kode error `SEAT_ALREADY_TAKEN`.
   - Di database PostgreSQL hanya ada **1** baris aktif (`HELD`) di `booking_seats` untuk `(showtime_id, C5)`.
5. Pengujian tambahan pada script/alur verifikasi: skenario **10 menit expired** (ketika `expires_at` sudah terlewati, request bayar `POST /api/bookings/:id/pay` mengembalikan `410 Gone` dan penonton lain berhasil memesan kursi `C5` kembali) serta skenario **RBAC** (token `USER` memanggil endpoint `/api/admin/*` ditolak `403 Forbidden`).

---

## 8. Keterbatasan Solusi Saat Ini

Walaupun solusi di atas sangat kuat dan akurat untuk skala aplikasi saat ini (ratusan hingga beberapa ribu pengguna bersamaan), ada beberapa keterbatasan arsitektural yang perlu dicatat secara jujur:

1. **Single Database Write Bottleneck:** Seluruh operasi lock dan insert pemesanan bertumpu pada satu instance PostgreSQL. Pada lonjakan trafik ekstrem, CPU dan I/O database akan menjadi titik kemacetan utama.
2. **Lock Contention & Connection Pool Exhaustion:** Jika ribuan request menargetkan kursi yang sama persis secara serentak, request yang menunggu `SELECT ... FOR UPDATE` akan menahan koneksi database tetap terbuka dalam antrean lock, yang berisiko menghabiskan *connection pool* backend dan menyebabkan *timeout* ke request lain.
3. **Denah Kursi Belum Real-Time Push:** Frontend saat ini mengambil status kursi lewat HTTP `GET /api/showtimes/:id/seats` saat halaman dimuat, di-refresh, atau setelah mendapat `409 Conflict`. Penonton yang sedang diam di halaman denah tidak langsung melihat perubahan warna kursi secara instan saat orang lain baru saja mengunci kursi tersebut.
4. **In-Process `BackgroundService` Tidak Aman untuk Multi-Instance:** Jika backend dijalankan lebih dari satu instance (*horizontal scaling*), worker pembersihan di dalam aplikasi akan berjalan ganda di tiap node tanpa koordinasi *distributed lock*.
5. **Simulasi Pembayaran Sederhana:** Endpoint `/pay` masih berupa simulasi internal. Di produksi nyata, integrasi dengan Payment Gateway membutuhkan *idempotency key*, verifikasi signature webhook, dan penanganan kasus user membayar tepat di batas detik ke-600 (*payment race condition / late webhook*).

---

## 9. Strategi Scaling Jika Pengguna Bertambah 100 Kali Lipat (100x Users)

Jika jumlah pengguna melonjak **100 kali lipat** (misalnya dari ribuan menjadi ratusan ribu penonton serentak saat *war* tiket film blockbuster), arsitektur akan diubah dari *single-node monolith + single DB* menjadi arsitektur terdistribusi seperti berikut:

### 9.1 Diagram Arsitektur Skala 100x

```mermaid
flowchart LR
    Users["100x Users (Ratusan Ribu Penonton)"] --> CDN["CDN & WAF (Static Frontend + DDoS Protection)"]
    CDN --> VWR["Virtual Waiting Room / Queue Gate"]
    VWR --> LB["Load Balancer & API Gateway (Rate Limiting via Redis)"]

    LB --> API1["Backend Instance 1 (Stateless)"]
    LB --> API2["Backend Instance 2..N (Auto-Scaled)"]
    LB --> WS["WebSocket / SSE Gateway (Real-Time Seat Map)"]

    API1 --> RedisLock["Redis Cluster (Distributed Lock, Cache, Pub/Sub)"]
    API2 --> RedisLock
    RedisLock -->|"Pub/Sub Seat Updates"| WS

    API1 -->|"Write Transaksi Lolos Lock"| PgBouncer["PgBouncer (Connection Pooler)"]
    API2 --> PgBouncer
    PgBouncer --> PrimaryDB[("PostgreSQL Primary (Partitioned / Sharded)")]
    PrimaryDB -->|"Streaming Replication"| ReadReplica[("PostgreSQL Read Replicas")]

    API1 -->|"Read Jadwal & Tiket"| ReadReplica
    API1 -->|"Async Event"| MQ["Message Queue (Kafka / RabbitMQ)"]
    MQ --> Worker["Background Workers (Ticket PDF/QR, Email, Expiry Event)"]
    Worker --> PrimaryDB
```

### 9.2 Perubahan Konkret yang Dilakukan per Layer

1. **Edge Layer, Rate Limiting, & Virtual Waiting Room:**
   - Letakkan Frontend SPA di **CDN** agar trafik statis tidak menyentuh server backend.
   - Pasang **Rate Limiting** di API Gateway (berbasis Redis) per IP/User untuk menahan spam bot/script *auto-clicker*.
   - Terapkan **Virtual Waiting Room** saat rilis tiket film besar: hanya sejumlah user yang aman ditampung sistem yang diizinkan masuk ke halaman pemilihan kursi secara bertahap agar database tidak tumbang oleh trafik puncak (*spike*).

2. **Distributed Seat Lock di Redis Sebelum Menyentuh PostgreSQL:**
   - Masalah utama 100x user adalah ribuan request memperebutkan kursi yang sama membuat antrean `FOR UPDATE` di PostgreSQL membengkak.
   - Solusinya, pindahkan pertahanan pertama ke **Redis Cluster** menggunakan operasi atomik `SET seat_lock:{showtimeId}:{seatId} {userId} NX EX 600` (atau Lua script untuk multi-kursi).
   - Operasi in-memory Redis memakan waktu `< 2 ms`. Jika 10.000 orang mengklik kursi C5 bersamaan, **1 orang lolos dalam hitungan milidetik**, dan **9.999 orang langsung ditolak `409 Conflict` di level Redis** tanpa pernah membuka transaksi atau mengunci baris di PostgreSQL. PostgreSQL hanya menerima trafik penulisan yang benar-benar sudah lolos lock.

3. **Pemisahan Read/Write & Aggressive Caching:**
   - Data daftar film, studio, dan jadwal tayang yang sering dibaca (*read-heavy*) disimpan di **Redis Cache** (Cache-Aside) dan **PostgreSQL Read Replicas**.
   - Denah kursi jadwal populer juga di-cache di Redis Hash (`showtime:{id}:seats`) sehingga `GET /api/showtimes/:id/seats` tidak membebani primary database.

4. **Real-Time Seat Map (WebSocket / SSE + Redis Pub/Sub):**
   - Begitu kursi dikunci, dibayar, atau dilepas, backend mem-publish event ke **Redis Pub/Sub**, lalu **WebSocket/SSE Gateway** mendorong pembaruan status kursi ke seluruh penonton yang sedang membuka jadwal tersebut. Ini secara drastis mengurangi *blind clicks* (penonton mengklik kursi yang sebenarnya baru saja diambil orang lain).

5. **Asynchronous Processing dengan Message Queue (RabbitMQ / Kafka):**
   - Pekerjaan non-kritis yang memakan waktu—seperti generate QR/PDF tiket, pengiriman email konfirmasi, dan pencatatan analitik—dipindahkan ke **Message Queue** agar endpoint pembayaran merespons cepat.
   - Mekanisme *expiration 10 menit* dapat ditangani oleh **Delayed Message / TTL Queue** atau **Redis Keyspace Notification** dengan worker terdistribusi (bukan cron di dalam node API).

6. **Skalabilitas Database (Connection Pooling, Partitioning, & Sharding):**
   - Tambahkan **PgBouncer** di depan PostgreSQL untuk menjaga jumlah koneksi aktif tetap efisien meskipun ada puluhan instance backend.
   - Terapkan **Table Partitioning** pada `bookings` dan `booking_seats` berdasarkan tanggal tayang (`showtime_date`) agar index tetap kecil dan cepat.
   - Jika volume transaksi terus membesar melampaui kapasitas satu primary node, lakukan **Database Sharding** berdasarkan `theater_id` / region bioskop atau rentang `showtime_id` karena transaksi antar jadwal tayang tidak saling bergantung.
