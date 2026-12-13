using CinemaTicket.Api.Data;
using CinemaTicket.Api.DTOs;
using CinemaTicket.Api.Helpers;
using CinemaTicket.Api.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicket.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[Authorize]
public class TicketsController(CinemaDbContext db) : ControllerBase
{
    [HttpGet("my")]
    public async Task<IActionResult> GetMyTickets()
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        var tickets = await db.tickets
            .AsNoTracking()
            .Include(t => t.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Movie)
            .Include(t => t.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Studio)
            .Include(t => t.Booking).ThenInclude(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
            .Where(t => t.Booking.user_id == userId.Value)
            .OrderByDescending(t => t.issued_at)
            .ToListAsync();

        var result = tickets.Select(t => new TicketDto
        {
            Id = t.id,
            BookingId = t.booking_id,
            TicketCode = t.ticket_code,
            MovieTitle = t.Booking.Showtime.Movie.title,
            StudioName = t.Booking.Showtime.Studio.name,
            StartTime = t.Booking.Showtime.start_time,
            EndTime = t.Booking.Showtime.end_time,
            TotalPrice = t.Booking.total_price,
            Seats = t.Booking.BookingSeats
                .OrderBy(bs => bs.Seat.row_label)
                .ThenBy(bs => bs.Seat.seat_number)
                .Select(bs => bs.Seat.seat_code)
                .ToList(),
            IssuedAt = t.issued_at
        }).ToList();

        return Ok(ApiResponse.Ok(result, "Daftar tiket berhasil diambil."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var userId = User.GetUserId();
        if (userId is null)
            return Unauthorized(ApiResponse.Fail("UNAUTHORIZED", "Token tidak valid."));

        var ticket = await db.tickets
            .AsNoTracking()
            .Include(t => t.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Movie)
            .Include(t => t.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Studio)
            .Include(t => t.Booking).ThenInclude(b => b.BookingSeats).ThenInclude(bs => bs.Seat)
            .FirstOrDefaultAsync(t => t.id == id);

        if (ticket is null)
            return NotFound(ApiResponse.Fail("TICKET_NOT_FOUND", "Tiket tidak ditemukan."));

        if (ticket.Booking.user_id != userId.Value && User.GetRole() != "ADMIN")
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail("FORBIDDEN", "Anda tidak memiliki izin mengakses tiket ini."));

        var dto = new TicketDto
        {
            Id = ticket.id,
            BookingId = ticket.booking_id,
            TicketCode = ticket.ticket_code,
            MovieTitle = ticket.Booking.Showtime.Movie.title,
            StudioName = ticket.Booking.Showtime.Studio.name,
            StartTime = ticket.Booking.Showtime.start_time,
            EndTime = ticket.Booking.Showtime.end_time,
            TotalPrice = ticket.Booking.total_price,
            Seats = ticket.Booking.BookingSeats
                .OrderBy(bs => bs.Seat.row_label)
                .ThenBy(bs => bs.Seat.seat_number)
                .Select(bs => bs.Seat.seat_code)
                .ToList(),
            IssuedAt = ticket.issued_at
        };

        return Ok(ApiResponse.Ok(dto, "Detail tiket berhasil diambil."));
    }
}