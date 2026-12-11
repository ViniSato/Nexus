namespace Nexos.Application.Expenses;

/// <summary>Despesa compartilhada visível ao usuário autenticado.</summary>
public sealed record ExpenseResponse(
    Guid Id,
    string Description,
    decimal Amount,
    string Category,
    DateOnly Date,
    Guid ResponsibleUserId,
    Guid GroupId,
    DateOnly? PaidDate,
    Guid? RecurringExpenseId,
    Guid CategoryId,
    Guid? OwnerUserId);
