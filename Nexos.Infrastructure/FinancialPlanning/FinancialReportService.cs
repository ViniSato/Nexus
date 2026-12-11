using System.Data;
using Microsoft.EntityFrameworkCore;
using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.FinancialPlanning;

internal sealed class FinancialReportService(NexosDbContext db, FinancialProjectionDataLoader loader)
    : IFinancialReportService
{
    public async Task<FinancialOperationResult<FinancialReport>> GetAsync(Guid userId, Guid groupId,
        FinancialReportRequest request, CancellationToken cancellationToken)
    {
        // Classifications, memberships and ledger rows must describe the same database snapshot.
        await using var snapshot = await db.Database.BeginTransactionAsync(
            db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, cancellationToken);
        var data = await loader.LoadForMemberAsync(userId, groupId, cancellationToken);
        if (data is null) return FinancialOperationResult<FinancialReport>.Failure(FinancialOperationError.NotFound);

        var members = await (from membership in db.GroupMembers
            join user in db.Users on membership.UserId equals user.Id
            where membership.GroupId == groupId
            orderby user.Name, user.Id
            select new ReportMember(user.Id, user.Name, membership.OpeningBalance)).ToArrayAsync(cancellationToken);
        var categories = await db.FinancialCategories.AsNoTracking().Where(x => x.GroupId == groupId)
            .OrderBy(x => x.Kind).ThenBy(x => x.Name).Select(x => new ReportCategory(x.Id, x.Name, x.Kind))
            .ToArrayAsync(cancellationToken);
        await snapshot.CommitAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var selected = request.MemberIds.ToHashSet();
        if (request.To > today || request.From > (request.To ?? today)
            || request.Months is not (3 or 6 or 12)
            || (request.Scope == MemberScope.Selected) != (selected.Count > 0)
            || selected.Except(members.Select(m => m.UserId)).Any()
            || (request.CategoryId.HasValue && !categories.Any(x => x.Id == request.CategoryId))
            || (request.Projection && (request.From.HasValue || request.To.HasValue))
            || (!request.Projection && (request.IncomeChangePercent != 0 || request.ExpenseChangePercent != 0)))
            return FinancialOperationResult<FinancialReport>.Failure(FinancialOperationError.InvalidReportFilter);

        if (!request.Projection)
        {
            var receipts = data.IncomeRealizations.Select(x => new CashMovement(x.Id, x.ReceivedDate,
                FinancialCategoryKind.Income, x.Description, x.CategoryId, x.OwnerUserId, x.Amount));
            var payments = data.Expenses.Select(x => new CashMovement(x.Id, x.PaidDate ?? x.Date, FinancialCategoryKind.Expense,
                x.Description, x.CategoryId, x.OwnerUserId, x.Amount, x.PaidDate.HasValue));
            var received = data.IncomeRealizations.Select(x => (x.IncomeId, x.OccurrenceDate)).ToHashSet();
            var expected = data.Incomes.SelectMany(x => FinancialProjectionCalculator.GetIncomeOccurrences(x,
                    request.From ?? x.ExpectedDate, request.To ?? today)
                .Where(date => !received.Contains((x.Id, date)))
                .Select(date => new CashMovement(x.Id, date, FinancialCategoryKind.Income, x.Description, x.CategoryId,
                    x.OwnerUserId, x.Amount, false)));
            var cash = FinancialReportCalculator.Cash(request.From, request.To ?? today, data.Group.InitialBalanceDate,
                data.Group.InitialBalance, members, selected, request.Scope, request.CategoryId,
                receipts.Concat(payments).Concat(expected));
            return FinancialOperationResult<FinancialReport>.Success(new(data.Group.Name, members, categories, cash, null, []));
        }

        bool Includes(Guid? owner, Guid category) =>
            FinancialReportCalculator.MatchesOwner(request.Scope, selected, owner)
            && (!request.CategoryId.HasValue || request.CategoryId == category);
        decimal shared = data.Group.InitialBalance - members.Sum(m => m.OpeningBalance);
        decimal opening = shared + members.Where(m => FinancialReportCalculator.MatchesOwner(
            request.Scope, selected, m.UserId)).Sum(m => m.OpeningBalance);
        var group = new Group { Id = groupId, InitialBalance = request.CategoryId.HasValue ? 0 : opening,
            InitialBalanceDate = request.CategoryId.HasValue ? DateOnly.MinValue : data.Group.InitialBalanceDate };
        var baseline = FinancialProjectionCalculator.Calculate(group, today, request.Months,
            data.Incomes.Where(x => Includes(x.OwnerUserId, x.CategoryId)).ToArray(),
            data.IncomeRealizations.Where(x => Includes(x.OwnerUserId, x.CategoryId)).ToArray(),
            data.Expenses.Where(x => Includes(x.OwnerUserId, x.CategoryId)).ToArray(),
            data.RecurringExpenses.Where(x => Includes(x.OwnerUserId, x.CategoryId)).ToArray(),
            data.IncomeRealizations, data.Expenses);
        var projection = FinancialReportCalculator.Simulate(baseline, request.IncomeChangePercent, request.ExpenseChangePercent);
        return FinancialOperationResult<FinancialReport>.Success(new(data.Group.Name, members, categories,
            null, projection, baseline.Periods.Select(x => x.ProjectedBalance).ToArray()));
    }
}
