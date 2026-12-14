CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- 1. Seed Users (kolom sesuai Entities.cs: id, username, email, pass_hash, role, created_at)
-- Login Admin: admin@bioskop.local / Admin123!
-- Login Penonton: penonton1@bioskop.local & penonton2@bioskop.local / User123!
INSERT INTO users (id, username, email, pass_hash, role, created_at) VALUES
  ('11111111-1111-1111-1111-111111111111', 'admin', 'admin@bioskop.local', crypt('Admin123!', gen_salt('bf', 11)), 'ADMIN', NOW()),
  ('22222222-2222-2222-2222-222222222222', 'penonton1', 'penonton1@bioskop.local', crypt('User123!', gen_salt('bf', 11)), 'USER', NOW()),
  ('33333333-3333-3333-3333-333333333333', 'penonton2', 'penonton2@bioskop.local', crypt('User123!', gen_salt('bf', 11)), 'USER', NOW())
ON CONFLICT (email) DO NOTHING;

-- 2. Seed Movies (2 Film contoh)
INSERT INTO movies (id, title, description, duration_minutes, genre, poster_url, created_at) VALUES
  ('aaaa1111-1111-1111-1111-111111111111', 'Interstellar', 'Petualangan luar angkasa menembus lubang cacing.', 169, 'Sci-Fi', 'https://placehold.co/300x450?text=Interstellar', NOW()),
  ('aaaa2222-2222-2222-2222-222222222222', 'The Dark Knight', 'Batman menghadapi Joker di kota Gotham.', 152, 'Action', 'https://placehold.co/300x450?text=The+Dark+Knight', NOW())
ON CONFLICT (id) DO NOTHING;

-- 3. Seed Studios (2 Studio)
INSERT INTO studios (id, name, total_rows, seats_per_row, created_at) VALUES
  ('bbbb1111-1111-1111-1111-111111111111', 'Studio 1', 5, 8, NOW()),
  ('bbbb2222-2222-2222-2222-222222222222', 'Studio 2', 6, 10, NOW())
ON CONFLICT (id) DO NOTHING;

-- 4. Auto-generate Kursi (Studio 1: A1..E8 = 40 kursi, Studio 2: A1..F10 = 60 kursi)
-- ON CONFLICT cocok dengan index unik kamu di CinemaDbContext: (studio_id, row_label, seat_number)
INSERT INTO seats (id, studio_id, row_label, seat_number, seat_code, created_at)
SELECT
  gen_random_uuid(),
  s.id,
  chr(64 + r),
  n,
  chr(64 + r) || n::text,
  NOW()
FROM studios s
CROSS JOIN LATERAL generate_series(1, s.total_rows) AS r
CROSS JOIN LATERAL generate_series(1, s.seats_per_row) AS n
ON CONFLICT (studio_id, row_label, seat_number) DO NOTHING;

-- 5. Seed Showtimes (2 Jadwal Tayang besok)
INSERT INTO showtimes (id, movie_id, studio_id, start_time, end_time, price, created_at) VALUES
  ('cccc1111-1111-1111-1111-111111111111', 'aaaa1111-1111-1111-1111-111111111111', 'bbbb1111-1111-1111-1111-111111111111', (CURRENT_DATE + 1) + TIME '06:00:00+00', (CURRENT_DATE + 1) + TIME '08:49:00+00', 50000, NOW()),
  ('cccc2222-2222-2222-2222-222222222222', 'aaaa2222-2222-2222-2222-222222222222', 'bbbb2222-2222-2222-2222-222222222222', (CURRENT_DATE + 1) + TIME '08:00:00+00', (CURRENT_DATE + 1) + TIME '10:32:00+00', 55000, NOW())
ON CONFLICT (id) DO NOTHING;