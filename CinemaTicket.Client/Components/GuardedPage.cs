using CinemaTicket.Client.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace CinemaTicket.Client.Components;

// Base class semua halaman terproteksi: cek login + role, baru panggil LoadAsync().
public abstract class GuardedPage : ComponentBase
{
    [Inject] protected AuthService Auth { get; set; } = null!;
    [Inject] protected NavigationManager Nav { get; set; } = null!;
    [Inject] protected ApiClient Api { get; set; } = null!;
    [Inject] protected IJSRuntime Js { get; set; } = null!;

    protected virtual string? RequiredRole => null;   // "ADMIN" untuk halaman admin
    protected bool Allowed { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        if (!Auth.IsLoggedIn) { Nav.NavigateTo("login"); return; }
        if (RequiredRole is not null && Auth.User!.Role != RequiredRole) { Nav.NavigateTo(""); return; }
        Allowed = true;
        await LoadAsync();
    }

    protected virtual Task LoadAsync() => Task.CompletedTask;
}