using CinemaTicket.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Services;

public class BookingExpirationService(CinemaDbContext db) : IBookingExpirationService
{
    public Task<int> ReleaseExpiredForShowtimeAsync(Guid showtimeId, CancellationToken ct = default)
    {
        return db.Database.ExecuteSqlInterpolatedAsync($@"
            WITH expired AS (
                UPDATE bookings
                SET status = 'EXPIRED'
                WHERE showtime_id = {showtimeId}
                  AND status = 'PENDING'
                  AND expires_at <= NOW()
                RETURNING id
            )
            UPDATE booking_seats
            SET status = 'RELEASED'
            WHERE booking_id IN (SELECT id FROM expired)
              AND status = 'HELD';
        ", ct);
    }

    public Task<int> ReleaseAllExpiredAsync(CancellationToken ct = default)
    {
        return db.Database.ExecuteSqlInterpolatedAsync($@"
            WITH expired AS (
                UPDATE bookings
                SET status = 'EXPIRED'
                WHERE status = 'PENDING'
                  AND expires_at <= NOW()
                RETURNING id
            )
            UPDATE booking_seats
            SET status = 'RELEASED'
            WHERE booking_id IN (SELECT id FROM expired)
              AND status = 'HELD';
        ", ct);
    }
}