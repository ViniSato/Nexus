using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Despesa recorrente prevista retornada pela API.</summary>
public sealed record RecurringExpenseResponse(
    Guid Id,
    string Description,
    decimal Amount,
    string Category,
    int DueDay,
    DateOnly StartDate,
    RecurrencePeriod RecurrencePeriod,
    bool IsActive,
    Guid GroupId,
    Guid CategoryId,
    Guid? OwnerUserId);
