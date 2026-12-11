namespace Nexos.Domain.Entities;

public sealed class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Category { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }

    public Guid? OwnerUserId { get; set; }

    public DateOnly Date { get; set; }

    public DateOnly? PaidDate { get; set; }

    public Guid? RecurringExpenseId { get; set; }

    public Guid UserId { get; set; }

    public Guid GroupId { get; set; }

    public Group Group { get; set; } = null!;
}
