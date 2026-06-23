namespace WinformTemplateServer.Contracts;

public sealed class ApiResponse<T>
{
    public bool Success { get; init; }

    public string? Message { get; init; }

    public T? Data { get; init; }

    public int? ErrorCode { get; init; }

    public bool IsTransportError { get; init; }

    public DateTime Timestamp { get; init; } = DateTime.Now;

    public static ApiResponse<T> Ok(T? data, string message = "OK")
    {
        return new ApiResponse<T>
        {
            Success = true,
            Message = message,
            Data = data,
            Timestamp = DateTime.Now
        };
    }

    public static ApiResponse<T> Fail(string message, int errorCode, T? data = default)
    {
        return new ApiResponse<T>
        {
            Success = false,
            Message = message,
            Data = data,
            ErrorCode = errorCode,
            IsTransportError = false,
            Timestamp = DateTime.Now
        };
    }
}
