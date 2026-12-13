using System.ComponentModel.DataAnnotations;

namespace CinemaTicket.Api.DTOs;

// ==================== PUBLIC MOVIES & SEATS ====================
public class MovieDetailDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Genre { get; set; } = "";
    public string PosterUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public List<ShowtimeDto> Showtimes { get; set; } = new();
}

public class SeatStatusDto
{
    public Guid Id { get; set; }
    public string RowLabel { get; set; } = "";
    public int SeatNumber { get; set; }
    public string SeatCode { get; set; } = "";
    public string Status { get; set; } = "AVAILABLE"; // AVAILABLE | HELD | BOOKED
}

public class ShowtimeSeatsResponseDto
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
    public List<SeatStatusDto> Seats { get; set; } = new();
}

// ==================== BOOKINGS ====================
public class CreateBookingRequest
{
    [Required(ErrorMessage = "ShowtimeId wajib diisi.")]
    public Guid? ShowtimeId { get; set; }

    [Required(ErrorMessage = "Minimal pilih 1 kursi.")]
    [MinLength(1, ErrorMessage = "Minimal pilih 1 kursi.")]
    public List<Guid> SeatIds { get; set; } = new();
}

public class BookingResponseDto
{
    public Guid BookingId { get; set; }
    public Guid ShowtimeId { get; set; }
    public string MovieTitle { get; set; } = "";
    public string StudioName { get; set; } = "";
    public DateTime StartTime { get; set; }
    public string Status { get; set; } = "";
    public int TotalPrice { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public List<string> Seats { get; set; } = new();
}

// ==================== TICKETS ====================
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