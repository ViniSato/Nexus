using Microsoft.EntityFrameworkCore;
using Nexos.Domain.Entities;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.FinancialPlanning;

internal sealed class FinancialProjectionDataLoader(NexosDbContext dbContext)
{
    public async Task<FinancialProjectionData?> LoadForMemberAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var groupData = await dbContext.Groups
            .AsNoTracking()
            .Where(group =>
                group.Id == groupId
                && dbContext.GroupMembers.Any(member =>
                    member.GroupId == groupId && member.UserId == userId))
            .Select(group => new
            {
                group.Id,
                group.Name,
                group.InitialBalance,
                group.InitialBalanceDate,
                MemberCount = dbContext.GroupMembers.Count(member => member.GroupId == groupId)
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (groupData is null)
        {
            return null;
        }

        Group group = new()
        {
            Id = groupData.Id,
            Name = groupData.Name,
            InitialBalance = groupData.InitialBalance,
            InitialBalanceDate = groupData.InitialBalanceDate
        };

        Income[] incomes = await dbContext.Incomes
            .AsNoTracking()
            .Where(income => income.GroupId == groupId)
            .ToArrayAsync(cancellationToken);

        IncomeRealization[] realizations = await dbContext.IncomeRealizations
            .AsNoTracking()
            .Where(realization => realization.Income.GroupId == groupId)
            .ToArrayAsync(cancellationToken);

        Expense[] expenses = await dbContext.Expenses
            .AsNoTracking()
            .Where(expense => expense.GroupId == groupId)
            .ToArrayAsync(cancellationToken);

        RecurringExpense[] recurringExpenses = await dbContext.RecurringExpenses
            .AsNoTracking()
            .Where(expense => expense.GroupId == groupId)
            .ToArrayAsync(cancellationToken);

        return new FinancialProjectionData(
            group,
            groupData.MemberCount,
            incomes,
            realizations,
            expenses,
            recurringExpenses);
    }
}

internal sealed record FinancialProjectionData(
    Group Group,
    int MemberCount,
    Income[] Incomes,
    IncomeRealization[] IncomeRealizations,
    Expense[] Expenses,
    RecurringExpense[] RecurringExpenses);
