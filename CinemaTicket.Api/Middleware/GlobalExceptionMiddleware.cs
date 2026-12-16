using System.Text.Json;
using CinemaTicket.Api.Responses;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CinemaTicket.Api.Middleware;

public class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger,
    IHostEnvironment env)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, ex.Code, ex.Message);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx &&
                                           pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            var (code, message) = pgEx.ConstraintName switch
            {
                "uq_active_showtime_seat" => ("SEAT_ALREADY_TAKEN", "Kursi sudah diambil oleh penonton lain."),
                "IX_users_email" => ("EMAIL_ALREADY_EXISTS", "Email sudah terdaftar."),
                "IX_users_username" => ("USERNAME_ALREADY_EXISTS", "Username sudah digunakan."),
                _ => ("CONFLICT", "Data konflik dengan data yang sudah ada.")
            };

            await WriteErrorAsync(context, StatusCodes.Status409Conflict, code, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            var message = env.IsDevelopment() ? ex.Message : "Terjadi kesalahan pada server.";
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError, "INTERNAL_SERVER_ERROR", message);
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        if (context.Response.HasStarted) return;

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var payload = ApiResponse.Fail(code, message);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }
}