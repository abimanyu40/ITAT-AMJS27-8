using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Helpers;
using CinemaTicket.Api.Models;
using CinemaTicket.Api.Responses;
using CinemaTicket.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController(CinemaDbContext db, IBookingExpirationService expirationService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateBookingRequest request)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        var distinctSeatIds = request.SeatIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (distinctSeatIds.Length == 0)
            return BadRequest(ApiResponse.Fail("INVALID_SEATS", "Minimal pilih 1 kursi yang valid."));

        var showtimeId = request.ShowtimeId!.Value;
        var showtime = await db.showtimes
            .AsNoTracking()
            .Include(s => s.Movie)
            .Include(s => s.Studio)
            .FirstOrDefaultAsync(s => s.id == showtimeId);

        if (showtime is null)
            return NotFound(ApiResponse.Fail("SHOWTIME_NOT_FOUND", "Jadwal tayang tidak ditemukan."));

        await using var tx = await db.Database.BeginTransactionAsync();

        // Lapis 1: Row-Level Lock + ORDER BY id ASC untuk mencegah deadlock
        var lockedSeats = await db.seats
            .FromSqlInterpolated($@"
                SELECT * FROM seats
                WHERE id = ANY({distinctSeatIds}) AND studio_id = {showtime.studio_id}
                ORDER BY id ASC
                FOR UPDATE")
            .AsNoTracking()
            .ToListAsync();

        if (lockedSeats.Count != distinctSeatIds.Length)
        {
            await tx.RollbackAsync();
            return BadRequest(ApiResponse.Fail("INVALID_SEATS", "Salah satu kursi tidak ditemukan atau bukan milik studio jadwal ini."));
        }

        await expirationService.ReleaseExpiredForShowtimeAsync(showtimeId);

       
        var takenSeatCodes = await db.booking_seats
            .AsNoTracking()
            .Where(bs => bs.showtime_id == showtimeId
                      && distinctSeatIds.Contains(bs.seat_id)
                      && (bs.status == "HELD" || bs.status == "BOOKED"))
            .OrderBy(bs => bs.Seat.row_label)
            .ThenBy(bs => bs.Seat.seat_number)
            .Select(bs => bs.Seat.seat_code)
            .ToListAsync();

        if (takenSeatCodes.Count > 0)
        {
            await tx.RollbackAsync();
            return Conflict(ApiResponse.Fail(
                "SEAT_ALREADY_TAKEN",
                $"Kursi {string.Join(", ", takenSeatCodes)} sudah diambil oleh penonton lain. Silakan pilih kursi yang tersedia."));
        }

        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(10);

        var booking = new Booking
        {
            id = Guid.NewGuid(),
            user_id = userId.Value,
            showtime_id = showtimeId,
            status = "PENDING",
            total_price = showtime.price * lockedSeats.Count,
            expires_at = expiresAt,
            created_at = now
        };

        var bookingSeats = lockedSeats.Select(seat => new BookingSeat
        {
            id = Guid.NewGuid(),
            booking_id = booking.id,
            showtime_id = showtimeId,
            seat_id = seat.id,
            status = "HELD",
            created_at = now
        }).ToList();

        db.bookings.Add(booking);
        db.booking_seats.AddRange(bookingSeats);

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        var seatCodes = lockedSeats
            .OrderBy(s => s.row_label)
            .ThenBy(s => s.seat_number)
            .Select(s => s.seat_code)
            .ToList();

        var dto = new BookingResponseDto
        {
            BookingId = booking.id,
            ShowtimeId = showtime.id,
            MovieTitle = showtime.Movie.title,
            StudioName = showtime.Studio.name,
            StartTime = showtime.start_time,
            Status = booking.status,
            TotalPrice = booking.total_price,
            ExpiresAt = booking.expires_at,
            PaidAt = booking.paid_at,
            Seats = seatCodes
        };

        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Ok(dto, "Kursi berhasil ditahan selama 10 menit. Segera selesaikan pembayaran."));
    }

    [HttpGet("my")]
    public async Task<IActionResult> GetMyBookings()
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        var bookings = await db.bookings
            .Include(b => b.Showtime).ThenInclude(s => s.Movie)
            .Include(b => b.Showtime).ThenInclude(s => s.Studio)
            .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
            .Where(b => b.user_id == userId.Value)
            .OrderByDescending(b => b.created_at)
            .ToListAsync();

        var now = DateTime.UtcNow;
        var hasChanges = false;
        foreach (var booking in bookings)
        {
            if (booking.status == "PENDING" && booking.expires_at <= now)
            {
                booking.status = "EXPIRED";
                foreach (var bs in booking.BookingSeats.Where(x => x.status == "HELD"))
                    bs.status = "RELEASED";
                hasChanges = true;
            }
        }

        if (hasChanges)
            await db.SaveChangesAsync();

        var result = bookings.Select(booking => new BookingResponseDto
        {
            BookingId = booking.id,
            ShowtimeId = booking.showtime_id,
            MovieTitle = booking.Showtime.Movie.title,
            StudioName = booking.Showtime.Studio.name,
            StartTime = booking.Showtime.start_time,
            Status = booking.status,
            TotalPrice = booking.total_price,
            ExpiresAt = booking.expires_at,
            PaidAt = booking.paid_at,
            Seats = booking.BookingSeats
                .OrderBy(bs => bs.Seat.row_label)
                .ThenBy(bs => bs.Seat.seat_number)
                .Select(bs => bs.Seat.seat_code)
                .ToList()
        }).ToList();

        return Ok(ApiResponse.Ok(result, "Daftar pemesanan berhasil diambil."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        var booking = await db.bookings
            .Include(b => b.Showtime).ThenInclude(s => s.Movie)
            .Include(b => b.Showtime).ThenInclude(s => s.Studio)
            .Include(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
            .FirstOrDefaultAsync(b => b.id == id);

        if (booking is null)
            return NotFound(ApiResponse.Fail("BOOKING_NOT_FOUND", "Pemesanan tidak ditemukan."));

        if (booking.user_id != userId.Value && User.GetRole() != "ADMIN")
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("FORBIDDEN", "Anda tidak memiliki izin mengakses pemesanan ini."));

        if (booking.status == "PENDING" && booking.expires_at <= DateTime.UtcNow)
        {
            booking.status = "EXPIRED";
            foreach (var bs in booking.BookingSeats.Where(x => x.status == "HELD"))
                bs.status = "RELEASED";
            await db.SaveChangesAsync();
        }

        var dto = new BookingResponseDto
        {
            BookingId = booking.id,
            ShowtimeId = booking.showtime_id,
            MovieTitle = booking.Showtime.Movie.title,
            StudioName = booking.Showtime.Studio.name,
            StartTime = booking.Showtime.start_time,
            Status = booking.status,
            TotalPrice = booking.total_price,
            ExpiresAt = booking.expires_at,
            PaidAt = booking.paid_at,
            Seats = booking.BookingSeats
                .OrderBy(bs => bs.Seat.row_label)
                .ThenBy(bs => bs.Seat.seat_number)
                .Select(bs => bs.Seat.seat_code)
                .ToList()
        };

        return Ok(ApiResponse.Ok(dto, "Detail pemesanan berhasil diambil."));
    }

    [HttpPost("{id:guid}/pay")]
    public async Task<IActionResult> Pay(Guid id)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        await using var tx = await db.Database.BeginTransactionAsync();

        var booking = await db.bookings
            .FromSqlInterpolated($"SELECT * FROM bookings WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync();

        if (booking is null)
        {
            await tx.RollbackAsync();
            return NotFound(ApiResponse.Fail("BOOKING_NOT_FOUND", "Pemesanan tidak ditemukan."));
        }

        if (booking.user_id != userId.Value)
        {
            await tx.RollbackAsync();
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("FORBIDDEN", "Anda tidak dapat membayar pemesanan milik pengguna lain."));
        }

        if (booking.status == "EXPIRED")
        {
            await tx.RollbackAsync();
            return StatusCode(StatusCodes.Status410Gone,
                ApiResponse.Fail("BOOKING_EXPIRED", "Waktu pemesanan 10 menit telah habis."));
        }

        if (booking.status != "PENDING")
        {
            await tx.RollbackAsync();
            return BadRequest(ApiResponse.Fail("INVALID_BOOKING_STATUS", $"Pemesanan berstatus {booking.status} tidak dapat dibayar."));
        }

        var bookingSeats = await db.booking_seats
            .Include(bs => bs.Seat)
            .Where(bs => bs.booking_id == booking.id)
            .ToListAsync();

        var now = DateTime.UtcNow;

        // Jika udah 10 menit -> mark EXPIRED, release kursi, COMMIT, lalu balas 410 Gone
        if (booking.expires_at <= now)
        {
            booking.status = "EXPIRED";
            foreach (var bs in bookingSeats)
                bs.status = "RELEASED";

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return StatusCode(StatusCodes.Status410Gone,
                ApiResponse.Fail("BOOKING_EXPIRED", "Waktu pemesanan 10 menit telah habis. Kursi telah dilepas kembali."));
        }

        booking.status = "CONFIRMED";
        booking.paid_at = now;
        foreach (var bs in bookingSeats)
            bs.status = "BOOKED";

        var ticket = new Ticket
        {
            id = Guid.NewGuid(),
            booking_id = booking.id,
            ticket_code = $"TKT-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            issued_at = now
        };

        db.tickets.Add(ticket);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        var showtime = await db.showtimes
            .AsNoTracking()
            .Include(s => s.Movie)
            .Include(s => s.Studio)
            .FirstAsync(s => s.id == booking.showtime_id);

        var ticketDto = new TicketDto
        {
            Id = ticket.id,
            BookingId = booking.id,
            TicketCode = ticket.ticket_code,
            MovieTitle = showtime.Movie.title,
            StudioName = showtime.Studio.name,
            StartTime = showtime.start_time,
            EndTime = showtime.end_time,
            TotalPrice = booking.total_price,
            Seats = bookingSeats
                .OrderBy(bs => bs.Seat.row_label)
                .ThenBy(bs => bs.Seat.seat_number)
                .Select(bs => bs.Seat.seat_code)
                .ToList(),
            IssuedAt = ticket.issued_at
        };

        return Ok(ApiResponse.Ok(ticketDto, "Pembayaran berhasil. Tiket telah diterbitkan."));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        await using var tx = await db.Database.BeginTransactionAsync();

        var booking = await db.bookings
            .FromSqlInterpolated($"SELECT * FROM bookings WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync();

        if (booking is null)
        {
            await tx.RollbackAsync();
            return NotFound(ApiResponse.Fail("BOOKING_NOT_FOUND", "Pemesanan tidak ditemukan."));
        }

        if (booking.user_id != userId.Value)
        {
            await tx.RollbackAsync();
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("FORBIDDEN", "Anda tidak dapat membatalkan pemesanan milik pengguna lain."));
        }

        if (booking.status != "PENDING")
        {
            await tx.RollbackAsync();
            return BadRequest(ApiResponse.Fail("INVALID_BOOKING_STATUS", $"Pemesanan berstatus {booking.status} tidak dapat dibatalkan."));
        }

        booking.status = "CANCELLED";

        var bookingSeats = await db.booking_seats
            .Where(bs => bs.booking_id == booking.id)
            .ToListAsync();

        foreach (var bs in bookingSeats)
            bs.status = "RELEASED";

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse.Ok(new { bookingId = booking.id, status = booking.status }, "Pemesanan dibatalkan dan kursi telah dilepas."));
    }
}