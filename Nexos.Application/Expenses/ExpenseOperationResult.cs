namespace Nexos.Application.Expenses;

public sealed record ExpenseOperationResult<T>(T? Value, ExpenseOperationError? Error)
{
    public bool Succeeded => Error is null;

    public static ExpenseOperationResult<T> Success(T value) => new(value, null);

    public static ExpenseOperationResult<T> Failure(ExpenseOperationError error) =>
        new(default, error);
}
