namespace Nexos.Application.FinancialPlanning;

public sealed record FinancialOperationResult<T>(
    T? Value,
    FinancialOperationError? Error)
{
    public bool Succeeded => Error is null;

    public static FinancialOperationResult<T> Success(T value) => new(value, null);

    public static FinancialOperationResult<T> Failure(FinancialOperationError error) =>
        new(default, error);
}
