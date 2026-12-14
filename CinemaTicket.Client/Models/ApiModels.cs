namespace CinemaTicket.Client.Models;

public class ApiWrapper<T>
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
    public ApiErrorDetail? Error { get; set; }
}

public class ApiErrorDetail
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public class LoginResponseDto
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }
    public UserProfileDto User { get; set; } = new();
}

public class UserProfileDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "USER";
    public DateTime CreatedAt { get; set; }
}

public class MovieDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public string Genre { get; set; } = string.Empty;
    public string? PosterUrl { get; set; }
}

public class StudioDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int TotalRows { get; set; }
    public int SeatsPerRow { get; set; }
    public int TotalSeats { get; set; }
}

public class ShowtimeDto
{
    public Guid Id { get; set; }
    public Guid MovieId { get; set; }
    public string MovieTitle { get; set; } = string.Empty;
    public Guid StudioId { get; set; }
    public string StudioName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int Price { get; set; }
}

public class ShowtimeSeatsResponseDto
{
    public Guid ShowtimeId { get; set; }
    public string MovieTitle { get; set; } = string.Empty;
    public string StudioName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public int Price { get; set; }
    public int TotalRows { get; set; }
    public int SeatsPerRow { get; set; }
    public List<SeatStatusDto> Seats { get; set; } = new();
}

public class SeatStatusDto
{
    public Guid Id { get; set; }
    public string RowLabel { get; set; } = string.Empty;
    public int SeatNumber { get; set; }
    public string SeatCode { get; set; } = string.Empty;
    public string Status { get; set; } = "AVAILABLE";
}

public class BookingResponseDto
{
    public Guid BookingId { get; set; }
    public Guid ShowtimeId { get; set; }
    public string MovieTitle { get; set; } = string.Empty;
    public string StudioName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public int TotalPrice { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public List<string> Seats { get; set; } = new();
}

public class TicketDto
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string MovieTitle { get; set; } = string.Empty;
    public string StudioName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int TotalPrice { get; set; }
    public List<string> Seats { get; set; } = new();
    public DateTime IssuedAt { get; set; }
}
