namespace Nexos.Application.Dashboard;

/// <summary>Total de despesas do mês agrupado por categoria.</summary>
public sealed record DashboardExpenseCategoryResponse(string Category, decimal Total);
