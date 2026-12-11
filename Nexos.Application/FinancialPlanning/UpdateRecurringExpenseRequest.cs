using System.ComponentModel.DataAnnotations;
using Nexos.Application.Validation;
using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Dados para atualizar uma despesa recorrente.</summary>
public sealed record UpdateRecurringExpenseRequest : ClassifiedFinancialRequest
{
    [Required]
    [StringLength(500)]
    public required string Description { get; init; }

    [PositiveMoneyAmount]
    public required decimal Amount { get; init; }

    [StringLength(100)]
    public string? Category { get; init; }

    [Range(1, 31)]
    public required int DueDay { get; init; }

    public required DateOnly StartDate { get; init; }

    [EnumDataType(typeof(RecurrencePeriod))]
    public required RecurrencePeriod RecurrencePeriod { get; init; }

    public required bool IsActive { get; init; }
}
