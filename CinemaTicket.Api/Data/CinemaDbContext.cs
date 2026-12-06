using CinemaTicket.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Data;

public class CinemaDbContext(DbContextOptions<CinemaDbContext> options) : DbContext(options)
{
    public DbSet<User> users => Set<User>();

    public DbSet<Movie> movies => Set<Movie>();
    public DbSet<Studio> studios => Set<Studio>();
    public DbSet<Seat> seats => Set<Seat>();
    public DbSet<Showtime> showtimes => Set<Showtime>(); 
    public DbSet<Booking> bookings => Set<Booking>();
    public DbSet<BookingSeat> booking_seats => Set<BookingSeat>();  
    public DbSet<Ticket> tickets => Set<Ticket>(); 

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasIndex(u => u.email).IsUnique();
        modelBuilder.Entity<User>().HasIndex(u => u.username).IsUnique();
        modelBuilder.Entity<Seat>().HasIndex(s => new { s.studio_id, s.row_label, s.seat_number }).IsUnique();
        modelBuilder.Entity<Ticket>().HasIndex(t => t.ticket_code).IsUnique();

         // Anti double-booking
        modelBuilder.Entity<BookingSeat>()
            .HasIndex(x => new { x.showtime_id, x.seat_id })
            .HasDatabaseName("uq_active_showtime_seat")
            .IsUnique()
            .HasFilter("status IN ('HELD', 'BOOKED')");

        // Index cepat untuk cek booking kadaluarsa 10 menit
        modelBuilder.Entity<Booking>()
            .HasIndex(x => x.expires_at)
            .HasDatabaseName("idx_bookings_pending_expires")
            .HasFilter("status = 'PENDING'");
    }


        
}



