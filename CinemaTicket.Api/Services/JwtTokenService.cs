using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CinemaTicket.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace CinemaTicket.Api.Services;

public class JwtTokenService(IConfiguration config) : IJwtTokenService
{
    public (string AccessToken, DateTime ExpiresAt) GenerateToken(User user)
    {
        var secretKey = config["Jwt:SecretKey"]
            ?? throw new InvalidOperationException("Jwt:SecretKey belum dikonfigurasi.");
        var issuer = config["Jwt:Issuer"] ?? "CinemaTicket.Api";
        var audience = config["Jwt:Audience"] ?? "CinemaTicket.Client";
        var expiresInMinutes = int.TryParse(config["Jwt:ExpiresInMinutes"], out var mins) ? mins : 120;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.id.ToString()),
            new("userId", user.id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.email),
            new("username", user.username),
            new("role", user.role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var expiresAt = DateTime.UtcNow.AddMinutes(expiresInMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials
        );

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}