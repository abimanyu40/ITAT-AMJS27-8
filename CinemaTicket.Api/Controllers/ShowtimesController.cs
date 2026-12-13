using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Responses;
using CinemaTicket.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/showtimes")]
public class ShowtimesController(CinemaDbContext db, IBookingExpirationService expirationService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll([FromQuery] Guid? movieId, [FromQuery] DateOnly? date)
    {
        var query = db.showtimes
            .AsNoTracking()
            .Include(s => s.Movie)
            .Include(s => s.Studio)
            .AsQueryable();

        if (movieId.HasValue)
            query = query.Where(s => s.movie_id == movieId.Value);

        if (date.HasValue)
        {
            var startUtc = DateTime.SpecifyKind(date.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var endUtc = startUtc.AddDays(1);
            query = query.Where(s => s.start_time >= startUtc && s.start_time < endUtc);
        }

        var showtimes = await query
            .OrderBy(s => s.start_time)
            .Select(s => new ShowtimeDto
            {
                Id = s.id,
                MovieId = s.movie_id,
                MovieTitle = s.Movie.title,
                StudioId = s.studio_id,
                StudioName = s.Studio.name,
                StartTime = s.start_time,
                EndTime = s.end_time,
                Price = s.price,
                CreatedAt = s.created_at
            })
            .ToListAsync();

        return Ok(ApiResponse.Ok(showtimes, "Daftar jadwal tayang berhasil diambil."));
    }

    [HttpGet("{id:guid}/seats")]
    [Authorize]
    public async Task<IActionResult> GetSeats(Guid id)
    {
        var showtime = await db.showtimes
            .AsNoTracking()
            .Include(s => s.Movie)
            .Include(s => s.Studio)
            .FirstOrDefaultAsync(s => s.id == id);

        if (showtime is null)
            return NotFound(ApiResponse.Fail("SHOWTIME_NOT_FOUND", "Jadwal tayang tidak ditemukan."));

        await expirationService.ReleaseExpiredForShowtimeAsync(id);

        var studioSeats = await db.seats
            .AsNoTracking()
            .Where(s => s.studio_id == showtime.studio_id)
            .OrderBy(s => s.row_label)
            .ThenBy(s => s.seat_number)
            .ToListAsync();

        var activeSeatStatuses = await db.booking_seats
            .AsNoTracking()
            .Where(bs => bs.showtime_id == id && (bs.status == "HELD" || bs.status == "BOOKED"))
            .ToDictionaryAsync(bs => bs.seat_id, bs => bs.status);

        var response = new ShowtimeSeatsResponseDto
        {
            ShowtimeId = showtime.id,
            MovieId = showtime.movie_id,
            MovieTitle = showtime.Movie.title,
            StudioId = showtime.studio_id,
            StudioName = showtime.Studio.name,
            TotalRows = showtime.Studio.total_rows,
            SeatsPerRow = showtime.Studio.seats_per_row,
            StartTime = showtime.start_time,
            EndTime = showtime.end_time,
            Price = showtime.price,
            Seats = studioSeats.Select(seat => new SeatStatusDto
            {
                Id = seat.id,
                RowLabel = seat.row_label,
                SeatNumber = seat.seat_number,
                SeatCode = seat.seat_code,
                Status = activeSeatStatuses.GetValueOrDefault(seat.id, "AVAILABLE")
            }).ToList()
        };

        return Ok(ApiResponse.Ok(response, "Denah kursi berhasil diambil."));
    }
}