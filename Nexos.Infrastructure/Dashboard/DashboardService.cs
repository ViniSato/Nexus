using Microsoft.EntityFrameworkCore;
using Nexos.Application.Dashboard;
using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Entities;
using Nexos.Infrastructure.FinancialPlanning;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.Dashboard;

internal sealed class DashboardService(
    NexosDbContext dbContext,
    FinancialProjectionDataLoader projectionDataLoader) : IDashboardService
{
    private const int DashboardItemLimit = 5;

    public async Task<DashboardResponse?> GetForGroupAsync(
        Guid userId,
        Guid groupId,
        int months,
        CancellationToken cancellationToken)
    {
        FinancialProjectionData? data = await projectionDataLoader.LoadForMemberAsync(
            userId,
            groupId,
            cancellationToken);
        if (data is null)
        {
            return null;
        }

        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        DateOnly asOfDate = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        DateOnly firstDayOfMonth = new(asOfDate.Year, asOfDate.Month, 1);
        DateOnly lastDayOfMonth = new(
            asOfDate.Year,
            asOfDate.Month,
            DateTime.DaysInMonth(asOfDate.Year, asOfDate.Month));

        FinancialProjectionResponse projection = FinancialProjectionCalculator.Calculate(
            data.Group,
            asOfDate,
            months,
            data.Incomes,
            data.IncomeRealizations,
            data.Expenses,
            data.RecurringExpenses);

        Expense[] expensesThisMonth = data.Expenses
            .Where(expense => expense.Date >= firstDayOfMonth && expense.Date <= lastDayOfMonth)
            .ToArray();

        DashboardExpenseCategoryResponse[] expensesByCategory = expensesThisMonth
            .GroupBy(expense => expense.Category)
            .Select(category => new DashboardExpenseCategoryResponse(
                category.Key,
                category.Sum(expense => expense.Amount)))
            .OrderByDescending(category => category.Total)
            .ThenBy(category => category.Category)
            .ToArray();

        DashboardRecentExpenseResponse[] recentExpenses = data.Expenses
            .OrderByDescending(expense => expense.Date)
            .ThenByDescending(expense => expense.Id)
            .Take(DashboardItemLimit)
            .Select(expense => new DashboardRecentExpenseResponse(
                expense.Id,
                expense.Description,
                expense.Amount,
                expense.Category,
                expense.Date,
                expense.PaidDate))
            .ToArray();

        DashboardUpcomingEventResponse[] groupEvents = await dbContext.Events
            .AsNoTracking()
            .Where(calendarEvent => calendarEvent.GroupId == groupId)
            .Select(calendarEvent => new DashboardUpcomingEventResponse(
                calendarEvent.Id,
                calendarEvent.Title,
                calendarEvent.Description,
                calendarEvent.StartsAt,
                calendarEvent.EndsAt))
            .ToArrayAsync(cancellationToken);

        DashboardUpcomingEventResponse[] upcomingEvents = groupEvents
            .Select(calendarEvent => calendarEvent with
            {
                StartsAt = calendarEvent.StartsAt.ToUniversalTime(),
                EndsAt = calendarEvent.EndsAt?.ToUniversalTime()
            })
            .Where(calendarEvent => calendarEvent.StartsAt >= nowUtc)
            .OrderBy(calendarEvent => calendarEvent.StartsAt)
            .ThenBy(calendarEvent => calendarEvent.Id)
            .Take(DashboardItemLimit)
            .ToArray();

        FinancialProjectionMonthResponse currentPeriod = projection.Periods[0];
        return new DashboardResponse(
            groupId,
            data.Group.Name,
            data.MemberCount,
            expensesThisMonth.Sum(expense => expense.Amount),
            currentPeriod.ForecastIncome,
            data.Group.InitialBalance,
            data.Group.InitialBalanceDate,
            currentPeriod.ProjectedBalance,
            projection.IsEstimate,
            projection.Disclaimer,
            upcomingEvents,
            recentExpenses,
            expensesByCategory,
            projection.Periods);
    }
}
