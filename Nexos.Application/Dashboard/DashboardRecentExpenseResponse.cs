namespace Nexos.Application.Dashboard;

/// <summary>Despesa recente exibida no dashboard.</summary>
public sealed record DashboardRecentExpenseResponse(
    Guid Id,
    string Description,
    decimal Amount,
    string Category,
    DateOnly Date,
    DateOnly? PaidDate);
