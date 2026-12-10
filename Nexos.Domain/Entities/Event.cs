namespace Nexos.Domain.Entities;

public sealed class Event
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset? EndsAt { get; set; }

    public Guid GroupId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public Group Group { get; set; } = null!;
}
