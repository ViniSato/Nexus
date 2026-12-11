namespace Nexos.Application.FinancialPlanning;

/// <summary>Representa uma ocorrência de receita efetivamente recebida.</summary>
public sealed record IncomeRealizationResponse(
    Guid Id,
    Guid IncomeId,
    DateOnly OccurrenceDate,
    DateOnly ReceivedDate,
    decimal Amount,
    Guid CategoryId,
    Guid? OwnerUserId,
    string Description);
