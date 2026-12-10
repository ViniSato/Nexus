namespace Nexos.Application.Expenses;

/// <summary>Resumo das despesas de um grupo por categoria e mês.</summary>
public sealed record ExpenseSummaryResponse(
    Guid GroupId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    decimal TotalAmount,
    IReadOnlyList<ExpenseCategorySummary> ByCategory,
    IReadOnlyList<ExpensePeriodSummary> ByMonth);
