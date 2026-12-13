using System.Globalization;
namespace CinemaTicket.Client.Models;

public static class Fmt
{
    public static string Rp(int v) => "Rp " + v.ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".");
    // Waktu dari server dianggap UTC
    public static DateTime Utc(DateTime d) => d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : d.ToUniversalTime();
    public static string Local(DateTime d) => Utc(d).ToLocalTime().ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture);
}