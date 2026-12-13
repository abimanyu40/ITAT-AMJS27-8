using System.Text.Json;
using CinemaTicket.Client.Models;
using Microsoft.JSInterop;

namespace CinemaTicket.Client.Services;

// Menyimpan sesi login (token + user) di localStorage browser.
public class AuthService(IJSRuntime js)
{
    private const string Key = "cinema_session";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string? Token { get; private set; }
    public UserProfile? User { get; private set; }
    public bool IsLoggedIn => Token is not null && User is not null;
    public bool IsAdmin => User?.Role == "ADMIN";
    public event Action? Changed;

    public async Task InitAsync()
    {
        try
        {
            var raw = await js.InvokeAsync<string?>("localStorage.getItem", Key);
            if (string.IsNullOrWhiteSpace(raw)) return;
            var s = JsonSerializer.Deserialize<LoginResponse>(raw, Json);
            if (s is not null && s.User is not null && Fmt.Utc(s.ExpiresAt) > DateTime.UtcNow)
            {
                Token = s.AccessToken;
                User = s.User;
            }
            else
            {
                await js.InvokeVoidAsync("localStorage.removeItem", Key);
            }
        }
        catch { /* sesi rusak: abaikan, user tinggal login ulang */ }
        Changed?.Invoke();
    }

    public async Task SetSessionAsync(LoginResponse s)
    {
        Token = s.AccessToken;
        User = s.User;
        await js.InvokeVoidAsync("localStorage.setItem", Key, JsonSerializer.Serialize(s, Json));
        Changed?.Invoke();
    }

    public async Task LogoutAsync()
    {
        Token = null;
        User = null;
        await js.InvokeVoidAsync("localStorage.removeItem", Key);
        Changed?.Invoke();
    }
}