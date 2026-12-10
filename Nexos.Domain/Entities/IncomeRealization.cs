namespace Nexos.Domain.Entities;

public sealed class IncomeRealization
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid IncomeId { get; set; }

    public DateOnly OccurrenceDate { get; set; }

    public DateOnly ReceivedDate { get; set; }

    public decimal Amount { get; set; }

    public Income Income { get; set; } = null!;
}
