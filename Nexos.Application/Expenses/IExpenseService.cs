namespace Nexos.Application.Expenses;

public interface IExpenseService
{
    Task<ExpenseOperationResult<ExpenseResponse>> CreateAsync(
        Guid currentUserId,
        CreateExpenseRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ExpenseResponse>> GetForUserAsync(
        Guid currentUserId,
        CancellationToken cancellationToken);

    Task<ExpenseResponse?> GetByIdForUserAsync(
        Guid currentUserId,
        Guid expenseId,
        CancellationToken cancellationToken);

    Task<ExpenseOperationResult<ExpenseResponse>> UpdateAsync(
        Guid currentUserId,
        Guid expenseId,
        UpdateExpenseRequest request,
        CancellationToken cancellationToken);

    Task<ExpenseOperationResult<bool>> DeleteAsync(
        Guid currentUserId,
        Guid expenseId,
        CancellationToken cancellationToken);

    Task<ExpenseOperationResult<ExpenseSummaryResponse>> GetSummaryAsync(
        Guid currentUserId,
        Guid groupId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken);
}
