namespace Nexos.Application.Expenses;

/// <summary>Total e quantidade de despesas de uma categoria.</summary>
public sealed record ExpenseCategorySummary(string Category, decimal TotalAmount, int ExpenseCount);
