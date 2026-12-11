using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Receita prevista retornada pela API.</summary>
public sealed record IncomeResponse(
    Guid Id,
    string Description,
    decimal Amount,
    DateOnly ExpectedDate,
    Guid CreatedByUserId,
    Guid GroupId,
    RecurrencePeriod? RecurrencePeriod,
    Guid CategoryId,
    Guid? OwnerUserId);
