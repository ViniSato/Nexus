namespace Nexos.Application.Expenses;

/// <summary>Total e quantidade de despesas de um mês do período consultado.</summary>
public sealed record ExpensePeriodSummary(int Year, int Month, decimal TotalAmount, int ExpenseCount);
