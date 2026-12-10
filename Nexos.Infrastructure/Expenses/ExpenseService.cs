using Microsoft.EntityFrameworkCore;
using Nexos.Application.Expenses;
using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Entities;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.Expenses;

public sealed class ExpenseService(NexosDbContext dbContext) : IExpenseService
{
    public async Task<ExpenseOperationResult<ExpenseResponse>> CreateAsync(
        Guid currentUserId,
        CreateExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PaidDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(
                ExpenseOperationError.InvalidPaidDate);
        }

        if (!await IsGroupMemberAsync(currentUserId, request.GroupId, cancellationToken))
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(
                ExpenseOperationError.GroupNotFound);
        }

        if (request.ResponsibleUserId != currentUserId
            && !await IsGroupMemberAsync(
                request.ResponsibleUserId,
                request.GroupId,
                cancellationToken))
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(
                ExpenseOperationError.ResponsibleUserNotMember);
        }

        ExpenseOperationError? recurringExpenseError = await ValidateRecurringExpenseAsync(
            request.RecurringExpenseId,
            request.GroupId,
            request.Date,
            null,
            cancellationToken);
        if (recurringExpenseError.HasValue)
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(recurringExpenseError.Value);
        }

        Expense expense = new()
        {
            Description = request.Description.Trim(),
            Amount = request.Amount,
            Category = request.Category.Trim(),
            Date = request.Date,
            PaidDate = request.PaidDate,
            RecurringExpenseId = request.RecurringExpenseId,
            UserId = request.ResponsibleUserId,
            GroupId = request.GroupId
        };

        dbContext.Expenses.Add(expense);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ExpenseOperationResult<ExpenseResponse>.Success(ToResponse(expense));
    }

    public async Task<IReadOnlyList<ExpenseResponse>> GetForUserAsync(
        Guid currentUserId,
        CancellationToken cancellationToken)
    {
        return await GetVisibleExpenses(currentUserId)
            .AsNoTracking()
            .OrderByDescending(expense => expense.Date)
            .ThenBy(expense => expense.Id)
            .Select(expense => new ExpenseResponse(
                expense.Id,
                expense.Description,
                expense.Amount,
                expense.Category,
                expense.Date,
                expense.UserId,
                expense.GroupId,
                expense.PaidDate,
                expense.RecurringExpenseId))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<ExpenseResponse?> GetByIdForUserAsync(
        Guid currentUserId,
        Guid expenseId,
        CancellationToken cancellationToken)
    {
        return await GetVisibleExpenses(currentUserId)
            .AsNoTracking()
            .Where(expense => expense.Id == expenseId)
            .Select(expense => new ExpenseResponse(
                expense.Id,
                expense.Description,
                expense.Amount,
                expense.Category,
                expense.Date,
                expense.UserId,
                expense.GroupId,
                expense.PaidDate,
                expense.RecurringExpenseId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ExpenseOperationResult<ExpenseResponse>> UpdateAsync(
        Guid currentUserId,
        Guid expenseId,
        UpdateExpenseRequest request,
        CancellationToken cancellationToken)
    {
        Expense? expense = await GetVisibleExpenses(currentUserId)
            .SingleOrDefaultAsync(candidate => candidate.Id == expenseId, cancellationToken);

        if (expense is null)
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(ExpenseOperationError.NotFound);
        }

        if (request.PaidDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(
                ExpenseOperationError.InvalidPaidDate);
        }

        if (request.ResponsibleUserId != currentUserId
            && !await IsGroupMemberAsync(
                request.ResponsibleUserId,
                expense.GroupId,
                cancellationToken))
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(
                ExpenseOperationError.ResponsibleUserNotMember);
        }

        Guid? recurringExpenseId = request.RecurringExpenseId ?? expense.RecurringExpenseId;
        ExpenseOperationError? recurringExpenseError = await ValidateRecurringExpenseAsync(
            recurringExpenseId,
            expense.GroupId,
            request.Date,
            expense.Id,
            cancellationToken);
        if (recurringExpenseError.HasValue)
        {
            return ExpenseOperationResult<ExpenseResponse>.Failure(recurringExpenseError.Value);
        }

        expense.Description = request.Description.Trim();
        expense.Amount = request.Amount;
        expense.Category = request.Category.Trim();
        expense.Date = request.Date;
        expense.PaidDate = request.PaidDate ?? expense.PaidDate;
        expense.RecurringExpenseId = recurringExpenseId;
        expense.UserId = request.ResponsibleUserId;

        await dbContext.SaveChangesAsync(cancellationToken);

        return ExpenseOperationResult<ExpenseResponse>.Success(ToResponse(expense));
    }

    public async Task<ExpenseOperationResult<bool>> DeleteAsync(
        Guid currentUserId,
        Guid expenseId,
        CancellationToken cancellationToken)
    {
        Expense? expense = await GetVisibleExpenses(currentUserId)
            .SingleOrDefaultAsync(candidate => candidate.Id == expenseId, cancellationToken);

        if (expense is null)
        {
            return ExpenseOperationResult<bool>.Failure(ExpenseOperationError.NotFound);
        }

        dbContext.Expenses.Remove(expense);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ExpenseOperationResult<bool>.Success(true);
    }

    public async Task<ExpenseOperationResult<ExpenseSummaryResponse>> GetSummaryAsync(
        Guid currentUserId,
        Guid groupId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        if (fromDate.HasValue && toDate.HasValue && fromDate > toDate)
        {
            return ExpenseOperationResult<ExpenseSummaryResponse>.Failure(
                ExpenseOperationError.InvalidDateRange);
        }

        if (!await IsGroupMemberAsync(currentUserId, groupId, cancellationToken))
        {
            return ExpenseOperationResult<ExpenseSummaryResponse>.Failure(
                ExpenseOperationError.GroupNotFound);
        }

        IQueryable<Expense> expenses = dbContext.Expenses
            .AsNoTracking()
            .Where(expense => expense.GroupId == groupId);

        if (fromDate.HasValue)
        {
            expenses = expenses.Where(expense => expense.Date >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            expenses = expenses.Where(expense => expense.Date <= toDate.Value);
        }

        var expenseAmounts = await expenses
            .Select(expense => new { expense.Amount, expense.Category, expense.Date })
            .ToArrayAsync(cancellationToken);

        decimal totalAmount = expenseAmounts.Sum(expense => expense.Amount);

        ExpenseCategorySummary[] byCategory = expenseAmounts
            .GroupBy(expense => expense.Category)
            .Select(category => new ExpenseCategorySummary(
                category.Key,
                category.Sum(expense => expense.Amount),
                category.Count()))
            .OrderBy(category => category.Category)
            .ToArray();

        ExpensePeriodSummary[] byMonth = expenseAmounts
            .GroupBy(expense => new { expense.Date.Year, expense.Date.Month })
            .Select(period => new ExpensePeriodSummary(
                period.Key.Year,
                period.Key.Month,
                period.Sum(expense => expense.Amount),
                period.Count()))
            .OrderBy(period => period.Year)
            .ThenBy(period => period.Month)
            .ToArray();

        return ExpenseOperationResult<ExpenseSummaryResponse>.Success(
            new ExpenseSummaryResponse(
                groupId,
                fromDate,
                toDate,
                totalAmount,
                byCategory,
                byMonth));
    }

    private IQueryable<Expense> GetVisibleExpenses(Guid userId) =>
        dbContext.Expenses.Where(expense =>
            dbContext.GroupMembers.Any(member =>
                member.GroupId == expense.GroupId && member.UserId == userId));

    private Task<bool> IsGroupMemberAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken) =>
        dbContext.GroupMembers
            .AnyAsync(
                member => member.UserId == userId && member.GroupId == groupId,
                cancellationToken);

    private async Task<ExpenseOperationError?> ValidateRecurringExpenseAsync(
        Guid? recurringExpenseId,
        Guid groupId,
        DateOnly expenseDate,
        Guid? currentExpenseId,
        CancellationToken cancellationToken)
    {
        if (!recurringExpenseId.HasValue)
        {
            return null;
        }

        RecurringExpense? recurringExpense = await dbContext.RecurringExpenses
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.Id == recurringExpenseId.Value && item.GroupId == groupId,
                cancellationToken);
        if (recurringExpense is null)
        {
            return ExpenseOperationError.RecurringExpenseNotFound;
        }

        if (!FinancialProjectionCalculator.IsRecurringExpenseOccurrence(
                recurringExpense,
                expenseDate))
        {
            return ExpenseOperationError.InvalidRecurringOccurrence;
        }

        IQueryable<Expense> matchingExpenses = dbContext.Expenses.Where(expense =>
            expense.RecurringExpenseId == recurringExpenseId.Value
            && expense.Date == expenseDate);
        if (currentExpenseId.HasValue)
        {
            matchingExpenses = matchingExpenses.Where(expense => expense.Id != currentExpenseId.Value);
        }

        return await matchingExpenses.AnyAsync(cancellationToken)
            ? ExpenseOperationError.DuplicateRecurringOccurrence
            : null;
    }

    private static ExpenseResponse ToResponse(Expense expense) =>
        new(
            expense.Id,
            expense.Description,
            expense.Amount,
            expense.Category,
            expense.Date,
            expense.UserId,
            expense.GroupId,
            expense.PaidDate,
            expense.RecurringExpenseId);
}
