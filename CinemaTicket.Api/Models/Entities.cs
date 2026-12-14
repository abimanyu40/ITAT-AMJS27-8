using System.ComponentModel.DataAnnotations.Schema;

namespace CinemaTicket.Api.Models;

[Table("users")]
public class User
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("username")] public String username { get; set; } = "";
    [Column("email")] public String email { get; set; } = "";
    [Column("pass_hash")] public String pass_hash { get; set; } = "";
    [Column("role")] public String role { get; set; } = "";
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow ;

}

[Table("movies")]
public class Movie
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("title")] public String title { get; set; } = "";
    [Column("description")] public String description { get; set; } = "";
    [Column("duration_minutes")] public int duration_minutes { get; set; } 
    [Column("genre")] public string genre { get; set; } = "";
    [Column("poster_url")] public String PosterUrl { get; set; } = "";
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow;
}

[Table("studios")]
public class Studio
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("name")] public string name { get; set; } = "";
    [Column("total_rows")] public int total_rows { get; set; }
    [Column("seats_per_row")] public int seats_per_row { get; set; }
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow;
    public List<Seat> Seats { get; set; } = new();
}

[Table("seats")]
public class Seat
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("studio_id")] public Guid studio_id { get; set; }
    [Column("row_label")] public string row_label { get; set; } = "";
    [Column("seat_number")] public int seat_number { get; set; }
    [Column("seat_code")] public string seat_code { get; set; } = "";
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow;
    [ForeignKey("studio_id")] public Studio Studio { get; set; } = null!;
}

[Table("showtimes")]
public class Showtime
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("movie_id")] public Guid movie_id { get; set; }
    [Column("studio_id")] public Guid studio_id { get; set; }
    [Column("start_time")] public DateTime start_time { get; set; }
    [Column("end_time")] public DateTime end_time { get; set; }
    [Column("price")] public int price { get; set; }
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow;
    [ForeignKey("movie_id")] public Movie Movie { get; set; } = null!;
    [ForeignKey("studio_id")] public Studio Studio { get; set; } = null!;
}

[Table("bookings")]
public class Booking
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("user_id")] public Guid user_id { get; set; }
    [Column("showtime_id")] public Guid showtime_id { get; set; }
    [Column("status")] public string status { get; set; } = "PENDING"; // PENDING | CONFIRMED | EXPIRED | CANCELLED
    [Column("total_price")] public int total_price { get; set; }
    [Column("expires_at")] public DateTime expires_at { get; set; }
    [Column("paid_at")] public DateTime? paid_at { get; set; }
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow;
    [ForeignKey("user_id")] public User User { get; set; } = null!;
    [ForeignKey("showtime_id")] public Showtime Showtime { get; set; } = null!;
    public List<BookingSeat> BookingSeats { get; set; } = new();
    public List<Ticket> Tickets { get; set; } = new();
}

[Table("booking_seats")]
public class BookingSeat
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("booking_id")] public Guid booking_id { get; set; }
    [Column("showtime_id")] public Guid showtime_id { get; set; }
    [Column("seat_id")] public Guid seat_id { get; set; }
    [Column("status")] public string status { get; set; } = "HELD"; // HELD | BOOKED | RELEASED
    [Column("created_at")] public DateTime created_at { get; set; } = DateTime.UtcNow;
    [ForeignKey("booking_id")] public Booking Booking { get; set; } = null!;
    [ForeignKey("showtime_id")] public Showtime Showtime { get; set; } = null!;
    [ForeignKey("seat_id")] public Seat Seat { get; set; } = null!;
}

[Table("tickets")]
public class Ticket
{
    [Column("id")] public Guid id { get; set; } = Guid.NewGuid();
    [Column("booking_id")] public Guid booking_id { get; set; }
    [Column("ticket_code")] public string ticket_code { get; set; } = "";
    [Column("issued_at")] public DateTime issued_at { get; set; } = DateTime.UtcNow;
    [ForeignKey("booking_id")] public Booking Booking { get; set; } = null!;
}