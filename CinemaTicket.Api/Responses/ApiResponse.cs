namespace CinemaTicket.Api.Responses;

public class ApiResponse<T>
{
    public bool success { get; set; } = true;
    public string? message { get; set; }
    public T? data { get; set; } 
}

public class ApiErrorDetail
{
    public string code { get; set; } = "" ;
    public string message { get; set; } = "" ;
}

public class ApiErrorResponse
{
    public bool success { get; set; } = false;
    public ApiErrorDetail error { get; set; } = new ApiErrorDetail(); 
}

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string? message = null) => new()
    {
        success = true,
        message = message,
        data = data
    };

    public static ApiErrorResponse Fail(string code, string message) => new()
    {
        success = false,
        error = new ApiErrorDetail { code = code, message = message }
    };
}
