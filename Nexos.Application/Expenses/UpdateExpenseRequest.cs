using System.ComponentModel.DataAnnotations;
using Nexos.Application.Validation;

namespace Nexos.Application.Expenses;

/// <summary>Dados para atualizar uma despesa existente.</summary>
public sealed record UpdateExpenseRequest
{
    [Required]
    [StringLength(500)]
    public required string Description { get; init; }

    [PositiveMoneyAmount]
    public required decimal Amount { get; init; }

    [Required]
    [StringLength(100)]
    public required string Category { get; init; }

    public required DateOnly Date { get; init; }

    [Required]
    public required Guid ResponsibleUserId { get; init; }

    public DateOnly? PaidDate { get; init; }

    public Guid? RecurringExpenseId { get; init; }
}
