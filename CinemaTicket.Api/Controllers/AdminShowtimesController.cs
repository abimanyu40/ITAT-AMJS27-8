using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Models;
using CinemaTicket.Api.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/admin/showtimes")]
[Authorize(Roles = "ADMIN")]
public class AdminShowtimesController(CinemaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var showtimes = await db.showtimes
            .AsNoTracking()
            .Include(s => s.Movie)
            .Include(s => s.Studio)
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

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ShowtimeRequest request)
    {
        var movie = await db.movies.AsNoTracking().FirstOrDefaultAsync(m => m.id == request.MovieId);
        if (movie is null)
            return NotFound(ApiResponse.Fail("MOVIE_NOT_FOUND", "Film tidak ditemukan."));

        var studio = await db.studios.AsNoTracking().FirstOrDefaultAsync(s => s.id == request.StudioId);
        if (studio is null)
            return NotFound(ApiResponse.Fail("STUDIO_NOT_FOUND", "Studio tidak ditemukan."));

        var startUtc = ToUtc(request.StartTime!.Value);
        var endUtc = request.EndTime.HasValue
            ? ToUtc(request.EndTime.Value)
            : startUtc.AddMinutes(movie.duration_minutes);

        if (endUtc <= startUtc)
            return BadRequest(ApiResponse.Fail("INVALID_TIME_RANGE", "Waktu selesai harus lebih besar dari waktu mulai."));


        var isOverlap = await db.showtimes.AnyAsync(s =>
            s.studio_id == request.StudioId &&
            startUtc < s.end_time &&
            endUtc > s.start_time);

        if (isOverlap)
            return Conflict(ApiResponse.Fail("SHOWTIME_OVERLAP", "Jadwal bentrok dengan jadwal tayang lain di studio yang sama."));

        var showtime = new Showtime
        {
            id = Guid.NewGuid(),
            movie_id = request.MovieId,
            studio_id = request.StudioId,
            start_time = startUtc,
            end_time = endUtc,
            price = request.Price,
            created_at = DateTime.UtcNow
        };

        db.showtimes.Add(showtime);
        await db.SaveChangesAsync();

        var dto = new ShowtimeDto
        {
            Id = showtime.id,
            MovieId = showtime.movie_id,
            MovieTitle = movie.title,
            StudioId = showtime.studio_id,
            StudioName = studio.name,
            StartTime = showtime.start_time,
            EndTime = showtime.end_time,
            Price = showtime.price,
            CreatedAt = showtime.created_at
        };

        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(dto, "Jadwal tayang berhasil dibuat."));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] ShowtimeRequest request)
    {
        var showtime = await db.showtimes.FirstOrDefaultAsync(s => s.id == id);
        if (showtime is null)
            return NotFound(ApiResponse.Fail("SHOWTIME_NOT_FOUND", "Jadwal tayang tidak ditemukan."));

        var movie = await db.movies.AsNoTracking().FirstOrDefaultAsync(m => m.id == request.MovieId);
        if (movie is null)
            return NotFound(ApiResponse.Fail("MOVIE_NOT_FOUND", "Film tidak ditemukan."));

        var studio = await db.studios.AsNoTracking().FirstOrDefaultAsync(s => s.id == request.StudioId);
        if (studio is null)
            return NotFound(ApiResponse.Fail("STUDIO_NOT_FOUND", "Studio tidak ditemukan."));

        if (showtime.studio_id != request.StudioId)
        {
            var hasBookings = await db.bookings.AnyAsync(b => b.showtime_id == id);
            if (hasBookings)
                return Conflict(ApiResponse.Fail("SHOWTIME_HAS_BOOKINGS", "Studio tidak dapat diganti karena jadwal ini sudah memiliki pemesanan."));
        }

        var startUtc = ToUtc(request.StartTime!.Value);
        var endUtc = request.EndTime.HasValue
            ? ToUtc(request.EndTime.Value)
            : startUtc.AddMinutes(movie.duration_minutes);

        if (endUtc <= startUtc)
            return BadRequest(ApiResponse.Fail("INVALID_TIME_RANGE", "Waktu selesai harus lebih besar dari waktu mulai."));


        var isOverlap = await db.showtimes.AnyAsync(s =>
            s.id != id &&
            s.studio_id == request.StudioId &&
            startUtc < s.end_time &&
            endUtc > s.start_time);

        if (isOverlap)
            return Conflict(ApiResponse.Fail("SHOWTIME_OVERLAP", "Jadwal bentrok dengan jadwal tayang lain di studio yang sama."));

        showtime.movie_id = request.MovieId;
        showtime.studio_id = request.StudioId;
        showtime.start_time = startUtc;
        showtime.end_time = endUtc;
        showtime.price = request.Price;

        await db.SaveChangesAsync();

        var dto = new ShowtimeDto
        {
            Id = showtime.id,
            MovieId = showtime.movie_id,
            MovieTitle = movie.title,
            StudioId = showtime.studio_id,
            StudioName = studio.name,
            StartTime = showtime.start_time,
            EndTime = showtime.end_time,
            Price = showtime.price,
            CreatedAt = showtime.created_at
        };

        return Ok(ApiResponse.Ok(dto, "Jadwal tayang berhasil diperbarui."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var showtime = await db.showtimes.FirstOrDefaultAsync(s => s.id == id);
        if (showtime is null)
            return NotFound(ApiResponse.Fail("SHOWTIME_NOT_FOUND", "Jadwal tayang tidak ditemukan."));

        var hasBookings = await db.bookings.AnyAsync(b => b.showtime_id == id);
        if (hasBookings)
            return Conflict(ApiResponse.Fail("SHOWTIME_HAS_BOOKINGS", "Jadwal tayang tidak dapat dihapus karena sudah memiliki pemesanan."));

        db.showtimes.Remove(showtime);
        await db.SaveChangesAsync();

        return Ok(ApiResponse.Ok(new { id }, "Jadwal tayang berhasil dihapus."));
    }

    private static DateTime ToUtc(DateTime dt) =>
        dt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            : dt.ToUniversalTime();
}