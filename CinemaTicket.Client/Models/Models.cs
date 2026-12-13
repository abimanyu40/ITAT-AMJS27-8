namespace CinemaTicket.Client.Models;

// Bentuk response backend: { success, message, data } atau { success:false, error:{code,message} }
public class ApiEnvelope<T>
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
    public ApiErrorBody? Error { get; set; }
}
public class ApiErrorBody { public string Code { get; set; } = ""; public string Message { get; set; } = ""; }

// Hasil "matang" yang dipakai halaman: sukses/gagal + pesan siap tampil
public class ApiResult<T>
{
    public bool Ok { get; set; }
    public T? Data { get; set; }
    public string? Message { get; set; }
    public int StatusCode { get; set; }
    public string? ErrorCode { get; set; }
    public string? Error { get; set; }
}

// ===== Auth =====
public class LoginRequest { public string Email { get; set; } = ""; public string Password { get; set; } = ""; }
public class RegisterRequest { public string Username { get; set; } = ""; public string Email { get; set; } = ""; public string Password { get; set; } = ""; }
public class UserProfile
{
    public Guid Id { get; set; }
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
public class LoginResponse
{
    public string AccessToken { get; set; } = "";
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }
    public UserProfile User { get; set; } = null!;
}

// ===== Admin (endpoint sudah ada di backend) =====
public class MovieDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Genre { get; set; } = "";
    public string PosterUrl { get; set; } = "";
}
public class MovieRequest
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Genre { get; set; } = "";
    public string PosterUrl { get; set; } = "";
}
public class StudioDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int TotalRows { get; set; }
    public int SeatsPerRow { get; set; }
    public int TotalSeats { get; set; }
}
public class StudioRequest
{
    public string Name { get; set; } = "";
    public int TotalRows { get; set; }
    public int SeatsPerRow { get; set; }
}
public class ShowtimeDto
{
    public Guid Id { get; set; }
    public Guid MovieId { get; set; }
    public string MovieTitle { get; set; } = "";
    public Guid StudioId { get; set; }
    public string StudioName { get; set; } = "";
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int Price { get; set; }
}
public class ShowtimeRequest
{
    public Guid MovieId { get; set; }
    public Guid StudioId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int Price { get; set; }
}

// ===== Penonton (sesuai backend: DTOs/BookingDtos.cs) =====
public class SeatDto
{
    public Guid Id { get; set; }
    public string RowLabel { get; set; } = "";
    public int SeatNumber { get; set; }
    public string SeatCode { get; set; } = "";
    public string Status { get; set; } = "AVAILABLE";   // AVAILABLE | HELD | BOOKED
}
public class ShowtimeSeatsDto
{
    public Guid ShowtimeId { get; set; }
    public Guid MovieId { get; set; }
    public string MovieTitle { get; set; } = "";
    public Guid StudioId { get; set; }
    public string StudioName { get; set; } = "";
    public int TotalRows { get; set; }
    public int SeatsPerRow { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int Price { get; set; }
    public List<SeatDto> Seats { get; set; } = new();
}
public class BookingRequest
{
    public Guid ShowtimeId { get; set; }
    public List<Guid> SeatIds { get; set; } = new();
}
public class BookingDto
{
    public Guid BookingId { get; set; }
    public Guid ShowtimeId { get; set; }
    public string MovieTitle { get; set; } = "";
    public string StudioName { get; set; } = "";
    public DateTime StartTime { get; set; }
    public string Status { get; set; } = "";        // PENDING | CONFIRMED | EXPIRED | CANCELLED
    public int TotalPrice { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public List<string> Seats { get; set; } = new();
}
public class TicketDto
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public string TicketCode { get; set; } = "";
    public string MovieTitle { get; set; } = "";
    public string StudioName { get; set; } = "";
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int TotalPrice { get; set; }
    public List<string> Seats { get; set; } = new();
    public DateTime IssuedAt { get; set; }
}