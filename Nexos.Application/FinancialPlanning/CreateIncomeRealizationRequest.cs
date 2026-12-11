using System.ComponentModel.DataAnnotations;
using Nexos.Application.Validation;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Dados para registrar o recebimento de uma ocorrência de receita.</summary>
public sealed record CreateIncomeRealizationRequest : ClassifiedFinancialRequest
{
    public required DateOnly OccurrenceDate { get; init; }

    public required DateOnly ReceivedDate { get; init; }

    [PositiveMoneyAmount]
    public required decimal Amount { get; init; }
}
