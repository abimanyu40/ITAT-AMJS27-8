namespace CinemaTicket.Api.Responses;

public class ApiException(int statusCode, string code, string message) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}