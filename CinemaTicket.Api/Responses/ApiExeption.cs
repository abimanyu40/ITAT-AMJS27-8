namespace CinemaTicket.Api.Responses;

public class ApiExeption(int statusCode, string code, string message) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}