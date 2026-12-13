namespace CinemaTicket.Api.Services;

public interface IBookingExpirationService
{
    Task<int> ReleaseExpiredForShowtimeAsync(Guid showtimeId, CancellationToken ct = default);
    Task<int> ReleaseAllExpiredAsync(CancellationToken ct = default);
}