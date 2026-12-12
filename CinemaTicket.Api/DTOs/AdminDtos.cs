using System.ComponentModel.DataAnnotations;

namespace CinemaTicket.Api.DTOs;

// ==================== MOVIES ====================
public class MovieRequest
{
    [Required(ErrorMessage = "Judul film wajib diisi.")]
    [StringLength(200)]
    public string Title { get; set; } = "";

    [StringLength(2000)]
    public string Description { get; set; } = "";

    [Range(1, 600, ErrorMessage = "Durasi film harus antara 1 sampai 600 menit.")]
    public int DurationMinutes { get; set; }

    [Required(ErrorMessage = "Genre wajib diisi.")]
    [StringLength(100)]
    public string Genre { get; set; } = "";

    [StringLength(1000)]
    public string PosterUrl { get; set; } = "";
}

public class MovieDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Genre { get; set; } = "";
    public string PosterUrl { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

// ==================== STUDIOS ====================
public class StudioRequest
{
    [Required(ErrorMessage = "Nama studio wajib diisi.")]
    [StringLength(100)]
    public string Name { get; set; } = "";

    [Range(1, 26, ErrorMessage = "Jumlah baris harus antara 1 sampai 26 (A-Z).")]
    public int TotalRows { get; set; }

    [Range(1, 50, ErrorMessage = "Jumlah kursi per baris harus antara 1 sampai 50.")]
    public int SeatsPerRow { get; set; }
}

public class StudioDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int TotalRows { get; set; }
    public int SeatsPerRow { get; set; }
    public int TotalSeats { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ==================== SHOWTIMES ====================
public class ShowtimeRequest
{
    [Required(ErrorMessage = "MovieId wajib diisi.")]
    public Guid MovieId { get; set; }

    [Required(ErrorMessage = "StudioId wajib diisi.")]
    public Guid StudioId { get; set; }

    [Required(ErrorMessage = "StartTime wajib diisi.")]
    public DateTime StartTime { get; set; }

    // Opsional: jika dikosongkan, otomatis dihitung StartTime + durasi film
    public DateTime? EndTime { get; set; }

    [Range(1000, 10000000, ErrorMessage = "Harga tiket minimal 1000.")]
    public int Price { get; set; }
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
    public DateTime CreatedAt { get; set; }
}