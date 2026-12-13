using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Models;
using CinemaTicket.Api.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/admin/studios")]
[Authorize(Roles = "ADMIN")]
public class AdminStudiosController(CinemaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var studios = await db.studios
            .AsNoTracking()
            .OrderBy(s => s.name)
            .Select(s => new StudioDto
            {
                Id = s.id,
                Name = s.name,
                TotalRows = s.total_rows,
                SeatsPerRow = s.seats_per_row,
                TotalSeats = s.total_rows * s.seats_per_row,
                CreatedAt = s.created_at
            })
            .ToListAsync();

        return Ok(ApiResponse.Ok(studios, "Daftar studio berhasil diambil."));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] StudioRequest request)
    {
        var name = request.Name.Trim();

        var nameExists = await db.studios.AnyAsync(s => s.name.ToLower() == name.ToLower());
        if (nameExists)
            return Conflict(ApiResponse.Fail("STUDIO_NAME_EXISTS", "Nama studio sudah digunakan."));

        var now = DateTime.UtcNow;
        var studio = new Studio
        {
            id = Guid.NewGuid(),
            name = name,
            total_rows = request.TotalRows,
            seats_per_row = request.SeatsPerRow,
            created_at = now
        };

        var seats = GenerateSeats(studio.id, request.TotalRows, request.SeatsPerRow, now);

        db.studios.Add(studio);
        db.seats.AddRange(seats);
        await db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(ToDto(studio), $"Studio dan {seats.Count} kursi berhasil dibuat."));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] StudioRequest request)
    {
        var studio = await db.studios.FirstOrDefaultAsync(s => s.id == id);
        if (studio is null)
            return NotFound(ApiResponse.Fail("STUDIO_NOT_FOUND", "Studio tidak ditemukan."));

        var name = request.Name.Trim();
        var nameExists = await db.studios.AnyAsync(s => s.id != id && s.name.ToLower() == name.ToLower());
        if (nameExists)
            return Conflict(ApiResponse.Fail("STUDIO_NAME_EXISTS", "Nama studio sudah digunakan."));

        var layoutChanged = studio.total_rows != request.TotalRows || studio.seats_per_row != request.SeatsPerRow;
        if (layoutChanged)
        {
            var hasShowtimes = await db.showtimes.AnyAsync(s => s.studio_id == id);
            if (hasShowtimes)
                return Conflict(ApiResponse.Fail("STUDIO_IN_USE", "Layout kursi tidak dapat diubah karena studio sudah memiliki jadwal tayang."));
        }

        await using var tx = await db.Database.BeginTransactionAsync();

        if (layoutChanged)
        {
            var oldSeats = await db.seats.Where(s => s.studio_id == id).ToListAsync();
            db.seats.RemoveRange(oldSeats);
            await db.SaveChangesAsync();

            var newSeats = GenerateSeats(studio.id, request.TotalRows, request.SeatsPerRow, DateTime.UtcNow);
            db.seats.AddRange(newSeats);
        }

        studio.name = name;
        studio.total_rows = request.TotalRows;
        studio.seats_per_row = request.SeatsPerRow;

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse.Ok(ToDto(studio), "Studio berhasil diperbarui."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var studio = await db.studios.FirstOrDefaultAsync(s => s.id == id);
        if (studio is null)
            return NotFound(ApiResponse.Fail("STUDIO_NOT_FOUND", "Studio tidak ditemukan."));

        var hasShowtimes = await db.showtimes.AnyAsync(s => s.studio_id == id);
        if (hasShowtimes)
            return Conflict(ApiResponse.Fail("STUDIO_HAS_SHOWTIMES", "Studio tidak dapat dihapus karena masih memiliki jadwal tayang."));

        db.studios.Remove(studio); // kursi di studio otomatis ikut terhapus lewat FK Cascade
        await db.SaveChangesAsync();

        return Ok(ApiResponse.Ok(new { id }, "Studio berhasil dihapus."));
    }

    private static List<Seat> GenerateSeats(Guid studioId, int totalRows, int seatsPerRow, DateTime createdAt)
    {
        var seats = new List<Seat>(totalRows * seatsPerRow);
        for (int r = 1; r <= totalRows; r++)
        {
            var rowLabel = ((char)('A' + r - 1)).ToString(); // 1 -> A, 2 -> B, ..., 26 -> Z
            for (int n = 1; n <= seatsPerRow; n++)
            {
                seats.Add(new Seat
                {
                    id = Guid.NewGuid(),
                    studio_id = studioId,
                    row_label = rowLabel,
                    seat_number = n,
                    seat_code = $"{rowLabel}{n}",
                    created_at = createdAt
                });
            }
        }
        return seats;
    }

    private static StudioDto ToDto(Studio s) => new()
    {
        Id = s.id,
        Name = s.name,
        TotalRows = s.total_rows,
        SeatsPerRow = s.seats_per_row,
        TotalSeats = s.total_rows * s.seats_per_row,
        CreatedAt = s.created_at
    };
}