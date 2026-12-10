namespace Nexos.Application.FinancialPlanning;

public interface IFinancialPlanningService
{
    Task<FinancialOperationResult<IncomeResponse>> CreateIncomeAsync(
        Guid userId,
        CreateIncomeRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<IncomeResponse>> GetIncomesAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<IncomeResponse>> UpdateIncomeAsync(
        Guid userId,
        Guid incomeId,
        UpdateIncomeRequest request,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<bool>> DeleteIncomeAsync(
        Guid userId,
        Guid incomeId,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<IncomeRealizationResponse>> CreateIncomeRealizationAsync(
        Guid userId,
        Guid incomeId,
        CreateIncomeRealizationRequest request,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<IReadOnlyList<IncomeRealizationResponse>>> GetIncomeRealizationsAsync(
        Guid userId,
        Guid incomeId,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<RecurringExpenseResponse>> CreateRecurringExpenseAsync(
        Guid userId,
        CreateRecurringExpenseRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RecurringExpenseResponse>> GetRecurringExpensesAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<RecurringExpenseResponse>> UpdateRecurringExpenseAsync(
        Guid userId,
        Guid recurringExpenseId,
        UpdateRecurringExpenseRequest request,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<bool>> DeleteRecurringExpenseAsync(
        Guid userId,
        Guid recurringExpenseId,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<FinancialSettingsResponse>> UpdateFinancialSettingsAsync(
        Guid userId,
        Guid groupId,
        UpdateFinancialSettingsRequest request,
        CancellationToken cancellationToken);

    Task<FinancialOperationResult<FinancialProjectionResponse>> GetProjectionAsync(
        Guid userId,
        Guid groupId,
        int months,
        CancellationToken cancellationToken);
}
