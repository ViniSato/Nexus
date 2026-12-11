using Nexos.Domain.Enums;

namespace Nexos.Domain.Entities;

public sealed class Income
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public DateOnly ExpectedDate { get; set; }

    public Guid UserId { get; set; }

    public Guid CategoryId { get; set; }

    public Guid? OwnerUserId { get; set; }

    public Guid GroupId { get; set; }

    public RecurrencePeriod? RecurrencePeriod { get; set; }

    public Group Group { get; set; } = null!;
}
