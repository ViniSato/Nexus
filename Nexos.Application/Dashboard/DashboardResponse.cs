using Nexos.Application.FinancialPlanning;

namespace Nexos.Application.Dashboard;

/// <summary>Resumo compartilhado do grupo e sua evolução financeira estimada.</summary>
public sealed record DashboardResponse(
    Guid GroupId,
    string GroupName,
    int MemberCount,
    decimal TotalExpensesThisMonth,
    decimal ForecastIncomeThisMonth,
    decimal ConfiguredBalance,
    DateOnly BalanceReferenceDate,
    decimal ProjectedBalance,
    bool IsEstimate,
    string Disclaimer,
    IReadOnlyList<DashboardUpcomingEventResponse> UpcomingEvents,
    IReadOnlyList<DashboardRecentExpenseResponse> RecentExpenses,
    IReadOnlyList<DashboardExpenseCategoryResponse> ExpensesByCategory,
    IReadOnlyList<FinancialProjectionMonthResponse> FinancialEvolution);
