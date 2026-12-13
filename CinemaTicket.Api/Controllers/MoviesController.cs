using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/movies")]
public class MoviesController(CinemaDbContext db) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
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

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(Guid id)
    {
        var movie = await db.movies
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.id == id);

        if (movie is null)
            return NotFound(ApiResponse.Fail("MOVIE_NOT_FOUND", "Film tidak ditemukan."));

        var showtimes = await db.showtimes
            .AsNoTracking()
            .Include(s => s.Studio)
            .Where(s => s.movie_id == id)
            .OrderBy(s => s.start_time)
            .Select(s => new ShowtimeDto
            {
                Id = s.id,
                MovieId = s.movie_id,
                MovieTitle = movie.title,
                StudioId = s.studio_id,
                StudioName = s.Studio.name,
                StartTime = s.start_time,
                EndTime = s.end_time,
                Price = s.price,
                CreatedAt = s.created_at
            })
            .ToListAsync();

        var dto = new MovieDetailDto
        {
            Id = movie.id,
            Title = movie.title,
            Description = movie.description,
            DurationMinutes = movie.duration_minutes,
            Genre = movie.genre,
            PosterUrl = movie.PosterUrl,
            CreatedAt = movie.created_at,
            Showtimes = showtimes
        };

        return Ok(ApiResponse.Ok(dto, "Detail film berhasil diambil."));
    }
}