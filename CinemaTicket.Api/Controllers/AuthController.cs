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
[Route("api/auth")]
public class AuthController(CinemaDbContext db, IJwtTokenService jwtService) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var username = request.Username.Trim();
        var email = request.Email.Trim().ToLowerInvariant();

        var emailExists = await db.users.AnyAsync(u => u.email.ToLower() == email);
        if (emailExists)
            return Conflict(ApiResponse.Fail("EMAIL_ALREADY_EXISTS", "Email sudah terdaftar."));

        var usernameExists = await db.users.AnyAsync(u => u.username.ToLower() == username.ToLower());
        if (usernameExists)
            return Conflict(ApiResponse.Fail("USERNAME_ALREADY_EXISTS", "Username sudah digunakan."));

        var user = new User
        {
            id = Guid.NewGuid(),
            username = username,
            email = email,
            pass_hash = BCrypt.Net.BCrypt.HashPassword(request.Password, workFactor: 11),
            role = "USER",
            created_at = DateTime.UtcNow
        };

        db.users.Add(user);
        await db.SaveChangesAsync();

        var profile = new UserProfileDto
        {
            Id = user.id,
            Username = user.username,
            Email = user.email,
            Role = user.role,
            CreatedAt = user.created_at
        };

        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(profile, "Registrasi berhasil."));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await db.users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.email.ToLower() == email);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.pass_hash))
            return Unauthorized(ApiResponse.Fail("INVALID_CREDENTIALS", "Email atau password salah."));

        var (token, expiresAt) = jwtService.GenerateToken(user);

        var response = new LoginResponseDto
        {
            AccessToken = token,
            TokenType = "Bearer",
            ExpiresAt = expiresAt,
            User = new UserProfileDto
            {
                Id = user.id,
                Username = user.username,
                Email = user.email,
                Role = user.role,
                CreatedAt = user.created_at
            }
        };

        return Ok(ApiResponse.Ok(response, "Login berhasil."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        var user = await db.users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.id == userId.Value);

        if (user is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Pengguna tidak ditemukan."));

        var profile = new UserProfileDto
        {
            Id = user.id,
            Username = user.username,
            Email = user.email,
            Role = user.role,
            CreatedAt = user.created_at
        };

        return Ok(ApiResponse.Ok(profile, "Profil pengguna berhasil diambil."));
    }
}