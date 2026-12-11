using Nexos.Domain.Enums;

namespace Nexos.Domain.Entities;

public sealed class RecurringExpense
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Category { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }

    public Guid? OwnerUserId { get; set; }

    public int DueDay { get; set; }

    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public RecurrencePeriod RecurrencePeriod { get; set; } = RecurrencePeriod.Monthly;

    public bool IsActive { get; set; } = true;

    public Guid GroupId { get; set; }

    public Group Group { get; set; } = null!;
}
