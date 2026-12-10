namespace Nexos.Application.Events;

public interface IEventService
{
    Task<EventOperationResult<EventResponse>> CreateAsync(
        Guid currentUserId,
        CreateEventRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<EventResponse>> GetForUserAsync(
        Guid currentUserId,
        CancellationToken cancellationToken);

    Task<EventResponse?> GetByIdForUserAsync(
        Guid currentUserId,
        Guid eventId,
        CancellationToken cancellationToken);

    Task<EventOperationResult<EventResponse>> UpdateAsync(
        Guid currentUserId,
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken cancellationToken);

    Task<EventOperationResult<bool>> DeleteAsync(
        Guid currentUserId,
        Guid eventId,
        CancellationToken cancellationToken);

    Task<EventOperationResult<IReadOnlyList<EventResponse>>> GetUpcomingForGroupAsync(
        Guid currentUserId,
        Guid groupId,
        CancellationToken cancellationToken);
}
