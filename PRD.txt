# Dokumen Arsitektur Sistem — Tema A: Tiket Bioskop (Kursi Rebutan)

---

## 1. Flow Diagram Alur Aplikasi (Termasuk Kasus Khusus)

### 1.1 Flowchart Alur Keseluruhan Aplikasi

```mermaid
flowchart TD
    Landing(["User membuka Aplikasi Web (/)"]) --> PublicHome["Halaman Daftar Film & Jadwal Tayang (GET /api/movies & /api/showtimes)"]
    PublicHome --> PilihAksi{"Pilih Jadwal atau Masuk?"}
    PilihAksi -->|"Klik Masuk / Daftar"| LoginPage["Halaman Login / Register"]
    PilihAksi -->|"Pilih Jadwal Tayang"| AuthCheck{"Sudah Login?"}

    AuthCheck -->|"Belum"| LoginPage
    LoginPage --> SubmitAuth["POST /api/auth/login atau /register"]
    SubmitAuth --> AuthValid{"Kredensial Valid?"}
    AuthValid -->|"Tidak"| ErrLogin["Tampilkan pesan error validasi"]
    AuthValid -->|"Ya"| RoleCheck{"Cek Role dari JWT"}

    RoleCheck -->|"ADMIN"| AdminDash["Admin Panel (/admin/movies)"]
    AdminDash --> AdminMenu{"Pilih Menu Admin"}
    AdminMenu -->|"Kelola Film"| CrudMovie["CRUD Film (/api/admin/movies)"]
    AdminMenu -->|"Kelola Studio"| CrudStudio["CRUD Studio & Auto-Generate Kursi (/api/admin/studios)"]
    AdminMenu -->|"Kelola Jadwal"| CrudShowtime["CRUD Jadwal Tayang (/api/admin/showtimes)"]

    RoleCheck -->|"USER (Penonton)"| PublicHome

    AuthCheck -->|"Sudah"| DenahKursi["Lihat Denah Kursi (GET /api/showtimes/:id/seats)"]
    DenahKursi --> PilihKursi["Pilih Kursi AVAILABLE lalu klik Pesan"]
    PilihKursi --> PostBooking["POST /api/bookings (Hold 10 Menit)"]
    PostBooking --> CekBentrok{"Sukses 201 atau Bentrok 409?"}
    CekBentrok -->|"409 Conflict"| ShowErr["Tampilkan pesan Kursi sudah diambil + Auto-Refresh Denah"]
    ShowErr --> DenahKursi
    CekBentrok -->|"201 Created"| Checkout["Halaman Checkout + Countdown Timer 10 Menit (/checkout/:id)"]
    Checkout --> AksiBayar{"Aksi Penonton"}
    AksiBayar -->|"Batalkan"| CancelReq["POST /api/bookings/:id/cancel -> Kursi RELEASED"]
    AksiBayar -->|"Bayar"| PayReq["POST /api/bookings/:id/pay"]
    PayReq --> CekExp{"Masih dalam 10 menit?"}
    CekExp -->|"Sudah Expired (410 Gone)"| ShowExp["Tampilkan Waktu Pemesanan Habis"]
    ShowExp --> DenahKursi
    CekExp -->|"Valid (200 OK)"| PesananSaya["Halaman Pesanan Saya (/tickets: GET /api/bookings/my & /api/tickets/my)"]
    PesananSaya -->|"Lanjutkan Pending"| Checkout
```

### 1.2 Flowchart Kasus Khusus (2 Penonton Memilih Kursi yang Sama Bersamaan)

```mermaid
flowchart TD
    Start(["Penonton A dan Penonton B memilih Kursi C5 pada jadwal yang sama"]) --> Click["Keduanya menekan tombol Pesan pada detik yang sama"]
    Click --> ReqA["Request A: POST /api/bookings (Kursi C5)"]
    Click --> ReqB["Request B: POST /api/bookings (Kursi C5)"]

    ReqA --> TxA["Mulai DB Transaction (A)"]
    ReqB --> TxB["Mulai DB Transaction (B)"]

    TxA --> LockA["SELECT * FROM seats WHERE id = ANY([C5]) ORDER BY id ASC FOR UPDATE"]
    TxB --> LockB["SELECT * FROM seats WHERE id = ANY([C5]) ORDER BY id ASC FOR UPDATE"]

    LockA -->|"Request A mendapat row lock lebih dulu"| ExpCheckA["Lazy Expiration: lepas hold C5 yang lewat 10 menit"]
    LockB -->|"Request B mengantre menunggu lock A dilepas"| WaitB["Menunggu Transaction A selesai (COMMIT / ROLLBACK)"]

    ExpCheckA --> CekA{"Apakah ada booking_seats aktif (HELD / BOOKED) pada C5?"}
    CekA -->|"Tidak ada (AVAILABLE)"| InsertA["INSERT bookings (PENDING, expires_at = +10 menit) dan booking_seats (HELD)"]
    InsertA --> CommitA["COMMIT Transaction A dan lepas lock"]
    CommitA --> ResA["Balas 201 Created ke Penonton A: Kursi ditahan 10 menit"]

    CommitA -->|"Lock dilepas"| WaitB
    WaitB --> ExpCheckB["Request B melanjutkan: cek expired hold pada C5"]
    ExpCheckB --> CekB{"Apakah ada booking_seats aktif (HELD / BOOKED) pada C5?"}
    CekB -->|"Ya, status HELD milik Penonton A"| RollbackB["ROLLBACK Transaction B"]
    RollbackB --> ResB["Balas 409 Conflict (SEAT_ALREADY_TAKEN) ke Penonton B"]
    ResB --> RefreshB["Frontend Penonton B tampilkan error dan auto-refresh denah kursi"]

    ResA --> Timer{"Apakah Penonton A membayar dalam 10 menit?"}
    Timer -->|"Ya, POST /api/bookings/:id/pay sebelum expires_at"| PayTx["DB Transaction: Ubah bookings ke CONFIRMED, booking_seats ke BOOKED, terbitkan tickets"]
    PayTx --> ResPay["Balas 200 OK: Tiket terbit"]

    Timer -->|"Tidak, lewat dari 10 menit"| Expire["Status bookings menjadi EXPIRED dan booking_seats menjadi RELEASED (Lazy Check / BackgroundService)"]
    Expire --> Available["Kursi C5 otomatis tersedia kembali (AVAILABLE)"]
```

---

## 2. Desain Data (ERD PostgreSQL)

### 2.1 Entity Relationship Diagram (ERD)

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

### 2.2 Constraint & Index Kritis Database
1. **Partial Unique Index Anti Double-Booking (`booking_seats`):**
   ```sql
   CREATE UNIQUE INDEX uq_active_showtime_seat
   ON booking_seats (showtime_id, seat_id)
   WHERE status IN ('HELD', 'BOOKED');
   ```
   Menjamin di level PostgreSQL bahwa satu pasangan `(showtime_id, seat_id)` tidak pernah memiliki lebih dari satu baris aktif (`HELD` / `BOOKED`). Ketika booking kadaluarsa atau dibatalkan, status berubah menjadi `RELEASED` sehingga kursi dapat dipesan ulang tanpa menghapus riwayat.
2. **Unique Constraint Entitas:** `UNIQUE (studio_id, row_label, seat_number)` pada `seats`, `UNIQUE (email)` & `UNIQUE (username)` pada `users`, serta `UNIQUE (ticket_code)` pada `tickets`.
3. **Partial Index Expired Hold (`bookings`):** `CREATE INDEX idx_bookings_pending_expires ON bookings (expires_at) WHERE status = 'PENDING';` untuk mempercepat query cleanup.
4. **Validasi Anti-Overlap Jadwal (`showtimes`):** Validasi rentang `start_time` dan `end_time` agar dua jadwal tidak bertabrakan pada `studio_id` yang sama.

---

## 3. Daftar Endpoint API

Semua endpoint menggunakan format JSON standar (`{ success, data, message }` atau `{ success: false, error: { code, message } }`). Endpoint terproteksi memerlukan header `Authorization: Bearer <JWT>`.

### 3.1 Autentikasi & Profil
| Method | Endpoint | Akses | Deskripsi | Status Code |
| :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Public | Registrasi akun penonton (`USER`) baru | `201`, `400`, `409` |
| `POST` | `/api/auth/login` | Public | Login dan mendapatkan JWT token beserta role | `200`, `401` |
| `GET` | `/api/auth/me` | `USER`, `ADMIN` | Mengambil profil pengguna yang sedang login | `200`, `401` |

### 3.2 Endpoint Admin (`ADMIN` Only)
*Pengguna ber-role `USER` yang mengakses endpoint di grup ini otomatis ditolak dengan `403 Forbidden`.*

| Method | Endpoint | Akses | Deskripsi | Status Code |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/admin/movies` | `ADMIN` | Mengambil daftar seluruh film | `200`, `403` |
| `POST` | `/api/admin/movies` | `ADMIN` | Menambah film baru | `201`, `400`, `403` |
| `PUT` | `/api/admin/movies/:id` | `ADMIN` | Memperbarui data film | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/admin/movies/:id` | `ADMIN` | Menghapus film | `200`, `403`, `404`, `409` |
| `GET` | `/api/admin/studios` | `ADMIN` | Mengambil daftar seluruh studio beserta total kursi | `200`, `403` |
| `POST` | `/api/admin/studios` | `ADMIN` | Membuat studio & auto-generate kursi (`A1..`) | `201`, `400`, `403`, `409` |
| `PUT` | `/api/admin/studios/:id` | `ADMIN` | Memperbarui nama/konfigurasi studio | `200`, `400`, `403`, `404`, `409` |
| `DELETE` | `/api/admin/studios/:id` | `ADMIN` | Menghapus studio | `200`, `403`, `404`, `409` |
| `GET` | `/api/admin/showtimes` | `ADMIN` | Mengambil daftar seluruh jadwal tayang | `200`, `403` |
| `POST` | `/api/admin/showtimes` | `ADMIN` | Membuat jadwal tayang film di studio | `201`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/admin/showtimes/:id` | `ADMIN` | Memperbarui jadwal tayang | `200`, `400`, `403`, `404`, `409` |
| `DELETE` | `/api/admin/showtimes/:id` | `ADMIN` | Menghapus jadwal tayang | `200`, `403`, `404`, `409` |

### 3.3 Endpoint Penonton
| Method | Endpoint | Akses | Deskripsi | Status Code |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/movies` | Public | Daftar seluruh film | `200` |
| `GET` | `/api/movies/:id` | Public | Detail film beserta jadwal tayangnya | `200`, `404` |
| `GET` | `/api/showtimes` | Public | Daftar jadwal tayang (filter opsional `movieId` / `date`) | `200` |
| `GET` | `/api/showtimes/:id/seats` | `USER`, `ADMIN` | Denah kursi jadwal tayang + status (`AVAILABLE`, `HELD`, `BOOKED`) | `200`, `404` |
| `POST` | `/api/bookings` | `USER`, `ADMIN` | Memesan & menahan kursi selama 10 menit (titik kritis concurrency) | `201`, `400`, `404`, `409` |
| `GET` | `/api/bookings/my` | `USER`, `ADMIN` | Daftar seluruh riwayat pemesanan user yang login (`PENDING`, `CONFIRMED`, `EXPIRED`, `CANCELLED`) | `200`, `401` |
| `GET` | `/api/bookings/:id` | Owner / `ADMIN` | Detail status booking & sisa waktu hold | `200`, `403`, `404` |
| `POST` | `/api/bookings/:id/pay` | Owner | Membayar booking `PENDING` -> `CONFIRMED` & menerbitkan tiket | `200`, `400`, `403`, `404`, `410` |
| `POST` | `/api/bookings/:id/cancel` | Owner | Membatalkan booking `PENDING` dan melepas kursi (`RELEASED`) | `200`, `400`, `403`, `404` |
| `GET` | `/api/tickets/my` | `USER`, `ADMIN` | Daftar seluruh tiket milik user yang login | `200`, `401` |
| `GET` | `/api/tickets/:id` | Owner / `ADMIN` | Detail tiket (kode tiket, film, studio, kursi, waktu tayang) | `200`, `403`, `404` |

---

## 4. Alasan Memilih Tech Stack

| Bagian | Teknologi Pilihan | Alasan Pemilihan |
| :--- | :--- | :--- |
| **Frontend** | **Blazor WebAssembly (.NET 8) + Tailwind CSS** | Menggunakan bahasa C# yang sama dengan backend tanpa berpindah ke JavaScript. Berjalan sebagai SPA terpisah yang berkomunikasi via REST API (`ApiClient` / `HttpClient` + JSON), menggunakan `AuthService` (`localStorage`) + `GuardedPage` untuk manajemen sesi & role, serta mendukung grid denah kursi (dengan auto-refresh tiap 10 detik & saat `409 Conflict`), halaman Pesanan Saya (`PENDING` & e-ticket), dan countdown timer 10 menit berbasis `expiresAt` server. |
| **Backend** | **ASP.NET Core Web API (.NET 8)** | C# *strongly-typed* meminimalkan bug tipe data, performa tinggi untuk request bersamaan, serta memiliki fitur bawaan yang tepat sasaran: RBAC via `[Authorize(Roles = "ADMIN")]`, validasi DTO otomatis, dan `BackgroundService` untuk cleanup hold kadaluarsa. |
| **Database** | **PostgreSQL 19** | Mendukung transaksi **ACID**, **Row-Level Locking (`SELECT ... FOR UPDATE`)**, dan **Partial Unique Index** sehingga pencegahan double-booking terjamin langsung di level engine database. |
| **Akses Database** | **EF Core (`Npgsql`)** | Memudahkan migrasi skema 8 tabel lewat `CinemaDbContext` & `dotnet ef`, sekaligus tetap mendukung raw SQL `SELECT ... FOR UPDATE` dan CTE cleanup secara eksplisit di dalam `BeginTransactionAsync()`. |
| **Autentikasi** | **JWT Bearer + `BCrypt.Net`** | Standar ringan dan stateless untuk autentikasi berbasis role (`ADMIN` & `USER`) serta hashing password yang aman. |
| **Dokumentasi API** | **Swagger (Swashbuckle)** | Bawaan ASP.NET Core Web API sehingga seluruh endpoint dapat langsung diuji secara interaktif. |

---

## 5. Cara Menyelesaikan Kasus Khusus

Untuk mencegah **double booking (race condition)** dan memastikan **seat hold 10 menit** berjalan akurat, sistem menerapkan **Solusi 3 Lapis (*Defense in Depth*)**:

1. **Lapis 1 — Pessimistic Row-Level Locking (`SELECT ... FOR UPDATE`) & Pencegahan Deadlock:**
   - Setiap `POST /api/bookings` dijalankan dalam satu **DB Transaction** (`BeginTransactionAsync()`).
   - Sebelum memeriksa ketersediaan kursi, backend mengunci baris kursi di tabel `seats`:
     ```sql
     SELECT * FROM seats
     WHERE id = ANY($1::uuid[]) AND studio_id = $2
     ORDER BY id ASC
     FOR UPDATE;
     ```
   - **`ORDER BY id ASC`** memastikan urutan penguncian selalu konsisten (jika User A memesan `[C5, C6]` dan User B memesan `[C6, C5]`, keduanya mengunci `C5` dulu lalu `C6`), sehingga potensi **deadlock** tereliminasi.
   - Penguncian hanya berlaku di level baris kursi tersebut sehingga transaksi di kursi atau jadwal lain tidak ikut terblokir. Request kedua mengantre sampai transaksi pertama `COMMIT`, lalu menemukan kursi sudah `HELD` dan langsung ditolak dengan `409 Conflict` (`SEAT_ALREADY_TAKEN`).

2. **Lapis 2 — Database Partial Unique Index (`uq_active_showtime_seat`):**
   - Sebagai jaring pengaman terakhir di level database, index `UNIQUE (showtime_id, seat_id) WHERE status IN ('HELD', 'BOOKED')` memaksa PostgreSQL menolak insert ganda dengan error `23505 (unique_violation)`, yang dipetakan oleh `GlobalExceptionMiddleware` menjadi `409 Conflict`.

3. **Lapis 3 — Hybrid Seat Hold 10 Menit (Lazy Expiration + Background Cleanup):**
   - **Lazy Expiration (Akurat di Detik ke-601):** Setiap kali `GET /api/showtimes/:id/seats` atau `POST /api/bookings` dipanggil, `BookingExpirationService` lebih dulu mengubah booking `PENDING` yang `expires_at <= NOW()` menjadi `EXPIRED` dan `booking_seats`-nya menjadi `RELEASED`.
   - **Background Cleanup (`ExpiredBookingCleanupService`):** `BackgroundService` berjalan tiap 1 menit untuk membersihkan booking kadaluarsa yang tidak tersentuh oleh request user.
   - **Validasi Pembayaran:** Saat `POST /api/bookings/:id/pay` dipanggil, transaksi mengunci baris booking (`SELECT * FROM bookings WHERE id = ... FOR UPDATE`) dan memverifikasi `status == 'PENDING'` serta `expires_at > NOW()`. Jika sudah melewati 10 menit, status diubah menjadi `EXPIRED`, kursi dilepas menjadi `RELEASED`, dan API mengembalikan `410 Gone`.

---

## 6. Keterbatasan Solusi & Perubahan Jika Pengguna Bertambah 100 Kali Lipat

### 6.1 Keterbatasan Solusi Saat Ini
1. **Single Database Write Bottleneck:** Seluruh transaksi lock dan insert pemesanan bertumpu pada satu instance PostgreSQL. Pada lonjakan trafik ekstrem, CPU dan I/O database menjadi titik kemacetan utama.
2. **Lock Contention & Connection Pool Exhaustion:** Jika ribuan request menargetkan kursi yang sama persis secara serentak, request yang mengantre `SELECT ... FOR UPDATE` akan menahan koneksi database tetap terbuka dan berisiko menghabiskan *connection pool* backend.
3. **Denah Kursi Belum Real-Time Push:** Frontend saat ini mengambil status kursi lewat HTTP `GET /api/showtimes/:id/seats` saat dimuat, *polling* otomatis tiap 10 detik, refresh manual, atau setelah `409 Conflict`. Masih ada jeda hingga 10 detik sebelum perubahan kursi dari penonton lain terlihat otomatis.
4. **In-Process `BackgroundService` Tidak Aman untuk Multi-Instance:** Jika backend di-scale horizontal ke banyak node, worker pembersihan akan berjalan bersamaan di setiap instance tanpa koordinasi *distributed lock*.
5. **Simulasi Pembayaran Sederhana:** Endpoint `/pay` masih simulasi internal; di produksi nyata integrasi Payment Gateway memerlukan *idempotency key*, verifikasi signature webhook, dan penanganan *late webhook* di batas detik ke-600.

### 6.2 Perubahan Jika Pengguna Bertambah 100 Kali Lipat (100x Users)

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

Perubahan konkret per layer:
1. **CDN, Rate Limiting, & Virtual Waiting Room:** Sajikan Frontend Blazor WASM lewat **CDN**, pasang **Rate Limiting** per IP/User di API Gateway untuk menahan bot, dan terapkan **Virtual Waiting Room** saat rilis film blockbuster agar trafik puncak masuk secara bertahap.
2. **Distributed Seat Lock di Redis Sebelum PostgreSQL:** Pindahkan pertahanan pertama ke **Redis Cluster** menggunakan `SET seat_lock:{showtimeId}:{seatId} {userId} NX EX 600` (atau Lua script untuk multi-kursi). Dari 10.000 request serentak pada kursi yang sama, 1 lolos dalam `< 2 ms` dan 9.999 langsung ditolak `409 Conflict` di Redis tanpa menahan koneksi atau antrean lock di PostgreSQL.
3. **Pemisahan Read/Write & Caching:** Arahkan operasi baca (*read-heavy* seperti daftar film, jadwal, tiket) ke **Redis Cache** dan **PostgreSQL Read Replicas**, serta cache denah kursi populer di Redis Hash (`showtime:{id}:seats`).
4. **Real-Time Seat Map (WebSocket / SSE + Redis Pub/Sub):** Ganti polling 10 detik dengan push update lewat **Redis Pub/Sub -> WebSocket/SSE Gateway** agar perubahan status kursi langsung tampil di semua penonton dan mengurangi *blind clicks*.
5. **Asynchronous Processing dengan Message Queue (RabbitMQ / Kafka):** Pindahkan pekerjaan non-kritis (generate QR/PDF tiket, email konfirmasi, analitik) dan *expiry event 10 menit* ke **Message Queue / Delayed Queue** yang diproses worker terdistribusi (menggantikan in-process `BackgroundService`).
6. **Skalabilitas Database (PgBouncer, Partitioning, & Sharding):** Pasang **PgBouncer** untuk pooling koneksi dari banyak instance backend, terapkan **Table Partitioning** pada `bookings` dan `booking_seats` berdasarkan tanggal tayang, dan lakukan **Database Sharding** berdasarkan region/bioskop atau `showtime_id` bila volume write melampaui satu primary node.
