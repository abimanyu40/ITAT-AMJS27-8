namespace CinemaTicket.Api.Services;

public class ExpiredBookingCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<ExpiredBookingCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var expirationService = scope.ServiceProvider.GetRequiredService<IBookingExpirationService>();
                var releasedSeats = await expirationService.ReleaseAllExpiredAsync(stoppingToken);

                if (releasedSeats > 0)
                    logger.LogInformation("Background cleanup: {Count} kursi dari booking kadaluarsa dilepas.", releasedSeats);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Gagal menjalankan background cleanup expired bookings.");
            }
        }
    }
}