using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Nexos.Application.FinancialPlanning;
using Nexos.Application.Validation;

namespace Nexos.Application.Expenses;

/// <summary>Dados para atualizar uma despesa existente.</summary>
public sealed record UpdateExpenseRequest : ClassifiedFinancialRequest
{
    [Required]
    [StringLength(500)]
    public required string Description { get; init; }

    [PositiveMoneyAmount]
    public required decimal Amount { get; init; }

    [StringLength(100)]
    public string? Category { get; init; }

    public required DateOnly Date { get; init; }

    public Guid? ResponsibleUserId { get; init; }

    public DateOnly? PaidDate
    {
        get;
        init { field = value; HasPaidDate = true; }
    }

    public Guid? RecurringExpenseId
    {
        get;
        init { field = value; HasRecurringExpenseId = true; }
    }

    [JsonIgnore]
    public bool HasPaidDate { get; private set; }

    [JsonIgnore]
    public bool HasRecurringExpenseId { get; private set; }
}
