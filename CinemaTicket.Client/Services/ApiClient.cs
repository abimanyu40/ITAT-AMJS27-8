using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CinemaTicket.Client.Models;
using Microsoft.AspNetCore.Components;

namespace CinemaTicket.Client.Services;

// Satu pintu untuk semua panggilan REST: pasang Bearer token, parse envelope, ubah error jadi pesan siap tampil.
public class ApiClient(HttpClient http, AuthService auth, NavigationManager nav)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<ApiResult<T>> GetAsync<T>(string path) => SendAsync<T>(HttpMethod.Get, path, null);
    public Task<ApiResult<T>> PostAsync<T>(string path, object? body = null) => SendAsync<T>(HttpMethod.Post, path, body);
    public Task<ApiResult<T>> PutAsync<T>(string path, object? body = null) => SendAsync<T>(HttpMethod.Put, path, body);
    public Task<ApiResult<object>> DeleteAsync(string path) => SendAsync<object>(HttpMethod.Delete, path, null);

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body)
    {
        using var req = new HttpRequestMessage(method, path);
        if (auth.Token is not null)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        if (body is not null)
            req.Content = JsonContent.Create(body, body.GetType(), options: Json);

        HttpResponseMessage resp;
        try
        {
            resp = await http.SendAsync(req);
        }
        catch (HttpRequestException)
        {
            return Fail<T>(0, "NETWORK_ERROR", "Tidak dapat terhubung ke server. Pastikan API berjalan dan koneksi stabil.");
        }

        var status = (int)resp.StatusCode;
        var raw = await resp.Content.ReadAsStringAsync();

        ApiEnvelope<T>? env = null;
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try { env = JsonSerializer.Deserialize<ApiEnvelope<T>>(raw, Json); }
            catch (JsonException) { /* bukan envelope: jatuh ke pesan default */ }
        }

        if (resp.IsSuccessStatusCode && (env is null || env.Success))
        {
            return new ApiResult<T>
            {
                Ok = true,
                StatusCode = status,
                Data = env is null ? default : env.Data,
                Message = env?.Message
            };
        }

        var code = env?.Error?.Code ?? $"HTTP_{status}";
        var msg = string.IsNullOrWhiteSpace(env?.Error?.Message) ? DefaultMessage(status) : env!.Error!.Message;

        // Token kedaluwarsa / tidak valid: keluarkan user
        if (status == 401 && auth.IsLoggedIn && code == "UNAUTHORIZED")
        {
            await auth.LogoutAsync();
            nav.NavigateTo("login");
        }
        return Fail<T>(status, code, msg);
    }

    private static ApiResult<T> Fail<T>(int status, string code, string msg) =>
        new() { Ok = false, StatusCode = status, ErrorCode = code, Error = msg };

    private static string DefaultMessage(int status) => status switch
    {
        400 => "Input tidak valid.",
        401 => "Silakan login terlebih dahulu.",
        403 => "Anda tidak memiliki izin untuk aksi ini.",
        404 => "Data tidak ditemukan.",
        409 => "Data konflik dengan data yang sudah ada.",
        410 => "Waktu pemesanan sudah habis.",
        >= 500 => "Terjadi kesalahan pada server.",
        _ => $"Permintaan gagal (HTTP {status})."
    };
}