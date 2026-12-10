namespace Nexos.Application.FinancialPlanning;

/// <summary>Projeção estimada de caixa mês a mês para um grupo.</summary>
public sealed record FinancialProjectionResponse(
    Guid GroupId,
    DateOnly AsOfDate,
    DateOnly InitialBalanceDate,
    decimal InitialBalance,
    int Months,
    bool IsEstimate,
    string Disclaimer,
    IReadOnlyList<FinancialProjectionMonthResponse> Periods);
