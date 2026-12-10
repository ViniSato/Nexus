namespace Nexos.Application.Dashboard;

/// <summary>Compromisso próximo exibido no dashboard.</summary>
public sealed record DashboardUpcomingEventResponse(
    Guid Id,
    string Title,
    string? Description,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt);
