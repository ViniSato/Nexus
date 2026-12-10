namespace Nexos.Application.Events;

public sealed record EventOperationResult<T>(
    T? Value,
    EventOperationError? Error)
{
    public bool Succeeded => Error is null;

    public static EventOperationResult<T> Success(T value) => new(value, null);

    public static EventOperationResult<T> Failure(EventOperationError error) =>
        new(default, error);
}
