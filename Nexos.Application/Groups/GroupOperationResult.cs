namespace Nexos.Application.Groups;

public sealed record GroupOperationResult<T>(
    T? Value,
    GroupOperationError? Error)
    where T : class
{
    public bool Succeeded => Value is not null;

    public static GroupOperationResult<T> Success(T value) => new(value, null);

    public static GroupOperationResult<T> Failure(GroupOperationError error) => new(null, error);
}
