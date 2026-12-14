using System.Net.Http.Headers;
using System.Text.Json;
using CinemaTicket.Client.Models;
using Microsoft.JSInterop;

namespace CinemaTicket.Client.Services;

public class AuthSessionService(IJSRuntime js, HttpClient http)
{
    private const string StorageKey = "cinema_auth_session";

    public string? Token { get; private set; }
    public UserProfileDto? CurrentUser { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Token) && CurrentUser is not null;
    public bool IsAdmin => CurrentUser?.Role == "ADMIN";

    public event Action? OnChange;

    public async Task InitializeAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var session = JsonSerializer.Deserialize<LoginResponseDto>(json);
                if (session is not null && session.ExpiresAt > DateTime.UtcNow)
                {
                    Token = session.AccessToken;
                    CurrentUser = session.User;
                    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
                }
                else
                {
                    await LogoutAsync();
                }
            }
        }
        catch { }

        OnChange?.Invoke();
    }

    public async Task SetSessionAsync(LoginResponseDto session)
    {
        Token = session.AccessToken;
        CurrentUser = session.User;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);

        var json = JsonSerializer.Serialize(session);
        await js.InvokeVoidAsync("localStorage.setItem", StorageKey, json);
        OnChange?.Invoke();
    }

    public async Task LogoutAsync()
    {
        Token = null;
        CurrentUser = null;
        http.DefaultRequestHeaders.Authorization = null;
        await js.InvokeVoidAsync("localStorage.removeItem", StorageKey);
        OnChange?.Invoke();
    }
}
