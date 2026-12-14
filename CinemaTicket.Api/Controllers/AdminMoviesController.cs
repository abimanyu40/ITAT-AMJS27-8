using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Models;
using CinemaTicket.Api.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/admin/movies")]
[Authorize(Roles = "ADMIN")]
public class AdminMoviesController(CinemaDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var movies = await db.movies
            .AsNoTracking()
            .OrderByDescending(m => m.created_at)
            .Select(m => new MovieDto
            {
                Id = m.id,
                Title = m.title,
                Description = m.description,
                DurationMinutes = m.duration_minutes,
                Genre = m.genre,
                PosterUrl = m.PosterUrl,
                CreatedAt = m.created_at
            })
            .ToListAsync();

        return Ok(ApiResponse.Ok(movies, "Daftar film berhasil diambil."));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MovieRequest request)
    {
        var movie = new Movie
        {
            id = Guid.NewGuid(),
            title = request.Title.Trim(),
            description = request.Description.Trim(),
            duration_minutes = request.DurationMinutes,
            genre = request.Genre.Trim(),
            PosterUrl = request.PosterUrl.Trim(),
            created_at = DateTime.UtcNow
        };

        db.movies.Add(movie);
        await db.SaveChangesAsync();

        var dto = ToDto(movie);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(dto, "Film berhasil ditambahkan."));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] MovieRequest request)
    {
        var movie = await db.movies.FirstOrDefaultAsync(m => m.id == id);
        if (movie is null)
            return NotFound(ApiResponse.Fail("MOVIE_NOT_FOUND", "Film tidak ditemukan."));

        movie.title = request.Title.Trim();
        movie.description = request.Description.Trim();
        movie.duration_minutes = request.DurationMinutes;
        movie.genre = request.Genre.Trim();
        movie.PosterUrl = request.PosterUrl.Trim();

        await db.SaveChangesAsync();

        return Ok(ApiResponse.Ok(ToDto(movie), "Film berhasil diperbarui."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var movie = await db.movies.FirstOrDefaultAsync(m => m.id == id);
        if (movie is null)
            return NotFound(ApiResponse.Fail("MOVIE_NOT_FOUND", "Film tidak ditemukan."));

        var hasShowtimes = await db.showtimes.AnyAsync(s => s.movie_id == id);
        if (hasShowtimes)
            return Conflict(ApiResponse.Fail("MOVIE_HAS_SHOWTIMES", "Film tidak dapat dihapus karena masih memiliki jadwal tayang."));

        db.movies.Remove(movie);
        await db.SaveChangesAsync();

        return Ok(ApiResponse.Ok(new { id }, "Film berhasil dihapus."));
    }

    private static MovieDto ToDto(Movie m) => new()
    {
        Id = m.id,
        Title = m.title,
        Description = m.description,
        DurationMinutes = m.duration_minutes,
        Genre = m.genre,
        PosterUrl = m.PosterUrl,
        CreatedAt = m.created_at
    };
}