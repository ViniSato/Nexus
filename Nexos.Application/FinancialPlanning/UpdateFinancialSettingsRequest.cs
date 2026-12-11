using System.ComponentModel.DataAnnotations;
using Nexos.Application.Validation;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Saldo inicial e data em que esse saldo foi apurado.</summary>
public sealed record UpdateFinancialSettingsRequest
{
    [FinancialBalance]
    public required decimal InitialBalance { get; init; }

    [Required]
    public required DateOnly InitialBalanceDate { get; init; }

    public IReadOnlyList<MemberOpeningBalance>? MemberBalances { get; init; }

    public decimal? SharedOpeningBalance { get; init; }
}

/// <summary>Parcela individual do saldo ao fim da data de referência.</summary>
public sealed record MemberOpeningBalance
{
    public required Guid UserId { get; init; }

    [FinancialBalance]
    public required decimal Amount { get; init; }
}
