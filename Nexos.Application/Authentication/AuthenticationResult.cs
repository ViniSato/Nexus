namespace Nexos.Application.Authentication;

public sealed record AuthenticationResult<T>(
    T? Value,
    IReadOnlyList<AuthenticationError> Errors)
    where T : class
{
    public bool Succeeded => Value is not null;

    public static AuthenticationResult<T> Success(T value) =>
        new(value, Array.Empty<AuthenticationError>());

    public static AuthenticationResult<T> Failure(IEnumerable<AuthenticationError> errors) =>
        new(null, errors.ToArray());
}
