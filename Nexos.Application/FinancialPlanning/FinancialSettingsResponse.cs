namespace Nexos.Application.FinancialPlanning;

/// <summary>Configuração financeira inicial de um grupo.</summary>
public sealed record FinancialSettingsResponse(
    Guid GroupId,
    decimal InitialBalance,
    DateOnly InitialBalanceDate,
    decimal SharedOpeningBalance);
