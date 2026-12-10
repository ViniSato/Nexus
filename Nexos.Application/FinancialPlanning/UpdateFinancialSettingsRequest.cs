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
}
