using CinemaTicket.Api.Models;

namespace CinemaTicket.Api.Services;

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAt) GenerateToken(User user);
}