using Microsoft.EntityFrameworkCore;
using Nexos.Application.Events;
using Nexos.Domain.Entities;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.Events;

public sealed class EventService(NexosDbContext dbContext) : IEventService
{
    public async Task<EventOperationResult<EventResponse>> CreateAsync(
        Guid currentUserId,
        CreateEventRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EndsAt.HasValue && request.EndsAt.Value < request.StartsAt)
        {
            return EventOperationResult<EventResponse>.Failure(
                EventOperationError.InvalidDateRange);
        }

        if (!await IsGroupMemberAsync(currentUserId, request.GroupId, cancellationToken))
        {
            return EventOperationResult<EventResponse>.Failure(EventOperationError.NotFound);
        }

        Event calendarEvent = new()
        {
            Title = request.Title.Trim(),
            Description = NormalizeDescription(request.Description),
            StartsAt = request.StartsAt.ToUniversalTime(),
            EndsAt = request.EndsAt?.ToUniversalTime(),
            GroupId = request.GroupId,
            CreatedByUserId = currentUserId
        };

        dbContext.Events.Add(calendarEvent);
        await dbContext.SaveChangesAsync(cancellationToken);

        return EventOperationResult<EventResponse>.Success(ToResponse(calendarEvent));
    }

    public async Task<IReadOnlyList<EventResponse>> GetForUserAsync(
        Guid currentUserId,
        CancellationToken cancellationToken)
    {
        EventResponse[] events = await GetVisibleEvents(currentUserId)
            .AsNoTracking()
            .Select(calendarEvent => new EventResponse(
                calendarEvent.Id,
                calendarEvent.Title,
                calendarEvent.Description,
                calendarEvent.StartsAt,
                calendarEvent.EndsAt,
                calendarEvent.GroupId,
                calendarEvent.CreatedByUserId))
            .ToArrayAsync(cancellationToken);

        return events
            .Select(NormalizeTimes)
            .OrderBy(calendarEvent => calendarEvent.StartsAt)
            .ThenBy(calendarEvent => calendarEvent.Id)
            .ToArray();
    }

    public async Task<EventResponse?> GetByIdForUserAsync(
        Guid currentUserId,
        Guid eventId,
        CancellationToken cancellationToken)
    {
        EventResponse? calendarEvent = await GetVisibleEvents(currentUserId)
            .AsNoTracking()
            .Where(calendarEvent => calendarEvent.Id == eventId)
            .Select(calendarEvent => new EventResponse(
                calendarEvent.Id,
                calendarEvent.Title,
                calendarEvent.Description,
                calendarEvent.StartsAt,
                calendarEvent.EndsAt,
                calendarEvent.GroupId,
                calendarEvent.CreatedByUserId))
            .SingleOrDefaultAsync(cancellationToken);

        return calendarEvent is null ? null : NormalizeTimes(calendarEvent);
    }

    public async Task<EventOperationResult<EventResponse>> UpdateAsync(
        Guid currentUserId,
        Guid eventId,
        UpdateEventRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EndsAt.HasValue && request.EndsAt.Value < request.StartsAt)
        {
            return EventOperationResult<EventResponse>.Failure(
                EventOperationError.InvalidDateRange);
        }

        Event? calendarEvent = await GetVisibleEvents(currentUserId)
            .SingleOrDefaultAsync(candidate => candidate.Id == eventId, cancellationToken);

        if (calendarEvent is null)
        {
            return EventOperationResult<EventResponse>.Failure(EventOperationError.NotFound);
        }

        calendarEvent.Title = request.Title.Trim();
        calendarEvent.Description = NormalizeDescription(request.Description);
        calendarEvent.StartsAt = request.StartsAt.ToUniversalTime();
        calendarEvent.EndsAt = request.EndsAt?.ToUniversalTime();

        await dbContext.SaveChangesAsync(cancellationToken);

        return EventOperationResult<EventResponse>.Success(ToResponse(calendarEvent));
    }

    public async Task<EventOperationResult<bool>> DeleteAsync(
        Guid currentUserId,
        Guid eventId,
        CancellationToken cancellationToken)
    {
        Event? calendarEvent = await GetVisibleEvents(currentUserId)
            .SingleOrDefaultAsync(candidate => candidate.Id == eventId, cancellationToken);

        if (calendarEvent is null)
        {
            return EventOperationResult<bool>.Failure(EventOperationError.NotFound);
        }

        dbContext.Events.Remove(calendarEvent);
        await dbContext.SaveChangesAsync(cancellationToken);

        return EventOperationResult<bool>.Success(true);
    }

    public async Task<EventOperationResult<IReadOnlyList<EventResponse>>> GetUpcomingForGroupAsync(
        Guid currentUserId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (!await IsGroupMemberAsync(currentUserId, groupId, cancellationToken))
        {
            return EventOperationResult<IReadOnlyList<EventResponse>>.Failure(
                EventOperationError.NotFound);
        }

        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        EventResponse[] groupEvents = await dbContext.Events
            .AsNoTracking()
            .Where(calendarEvent => calendarEvent.GroupId == groupId)
            .Select(calendarEvent => new EventResponse(
                calendarEvent.Id,
                calendarEvent.Title,
                calendarEvent.Description,
                calendarEvent.StartsAt,
                calendarEvent.EndsAt,
                calendarEvent.GroupId,
                calendarEvent.CreatedByUserId))
            .ToArrayAsync(cancellationToken);

        EventResponse[] events = groupEvents
            .Select(NormalizeTimes)
            .Where(calendarEvent => calendarEvent.StartsAt >= nowUtc)
            .OrderBy(calendarEvent => calendarEvent.StartsAt)
            .ThenBy(calendarEvent => calendarEvent.Id)
            .ToArray();

        return EventOperationResult<IReadOnlyList<EventResponse>>.Success(events);
    }

    private IQueryable<Event> GetVisibleEvents(Guid userId) =>
        dbContext.Events.Where(calendarEvent =>
            dbContext.GroupMembers.Any(member =>
                member.GroupId == calendarEvent.GroupId && member.UserId == userId));

    private Task<bool> IsGroupMemberAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken) =>
        dbContext.GroupMembers.AnyAsync(
            member => member.UserId == userId && member.GroupId == groupId,
            cancellationToken);

    private static string? NormalizeDescription(string? description)
    {
        string? normalized = description?.Trim();
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    private static EventResponse ToResponse(Event calendarEvent) =>
        new(
            calendarEvent.Id,
            calendarEvent.Title,
            calendarEvent.Description,
            calendarEvent.StartsAt.ToUniversalTime(),
            calendarEvent.EndsAt?.ToUniversalTime(),
            calendarEvent.GroupId,
            calendarEvent.CreatedByUserId);

    private static EventResponse NormalizeTimes(EventResponse calendarEvent) =>
        calendarEvent with
        {
            StartsAt = calendarEvent.StartsAt.ToUniversalTime(),
            EndsAt = calendarEvent.EndsAt?.ToUniversalTime()
        };
}
