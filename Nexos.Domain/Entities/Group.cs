namespace Nexos.Domain.Entities;

public sealed class Group
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public decimal InitialBalance { get; set; }

    public DateOnly InitialBalanceDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public ICollection<GroupMember> Members { get; set; } = new List<GroupMember>();

    public ICollection<Expense> Expenses { get; set; } = new List<Expense>();

    public ICollection<Event> Events { get; set; } = new List<Event>();

    public ICollection<Income> Incomes { get; set; } = new List<Income>();

    public ICollection<RecurringExpense> RecurringExpenses { get; set; } = new List<RecurringExpense>();

    public ICollection<GroupInvitation> Invitations { get; set; } = new List<GroupInvitation>();
}
