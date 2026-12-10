namespace Nexos.Application.Events;

/// <summary>Representa um compromisso retornado pela API.</summary>
public sealed record EventResponse(
    Guid Id,
    string Title,
    string? Description,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    Guid GroupId,
    Guid CreatedByUserId);
