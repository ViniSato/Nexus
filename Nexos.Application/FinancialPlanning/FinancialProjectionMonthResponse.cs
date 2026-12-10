namespace Nexos.Application.FinancialPlanning;

/// <summary>Valores realizados, previstos e saldo final estimado de um mês.</summary>
public sealed record FinancialProjectionMonthResponse(
    DateOnly Month,
    decimal StartingBalance,
    decimal RealizedIncome,
    decimal ForecastIncome,
    decimal RealizedExpenses,
    decimal ForecastExpenses,
    decimal ProjectedBalance);
