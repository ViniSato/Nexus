using System.ComponentModel.DataAnnotations;
using Nexos.Application.Validation;
using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Dados para cadastrar uma receita prevista.</summary>
public sealed record CreateIncomeRequest : ClassifiedFinancialRequest
{
    [Required]
    [StringLength(500)]
    public required string Description { get; init; }

    [PositiveMoneyAmount]
    public required decimal Amount { get; init; }

    public required DateOnly ExpectedDate { get; init; }

    [EnumDataType(typeof(RecurrencePeriod))]
    public RecurrencePeriod? RecurrencePeriod { get; init; }

    [Required]
    public required Guid GroupId { get; init; }
}
