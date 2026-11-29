namespace EquipmentBorrowing.Desktop.Http;

public enum ApiErrorKind
{
    None,
    Invalid,        // 400 and other client errors
    NotFound,       // 404
    Conflict,       // 409
    ServerError,    // a response was received with status 500 or higher
    Unreachable,    // no HTTP response was received
    OutcomeUnknown  // a change may or may not have been saved
}

public sealed record ApiResult<T>(T? Value, ApiErrorKind Error, string Message) where T : class
{
    public bool Success => Error == ApiErrorKind.None;
}
