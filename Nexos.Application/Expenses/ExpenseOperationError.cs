namespace Nexos.Application.Expenses;

public enum ExpenseOperationError
{
    NotFound,
    GroupNotFound,
    ResponsibleUserNotMember,
    InvalidDateRange,
    InvalidPaidDate,
    RecurringExpenseNotFound,
    InvalidRecurringOccurrence,
    DuplicateRecurringOccurrence,
    InvalidCategory,
    InvalidOwner
}
