using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

public static class FinancialReportCalculator
{
    public static bool MatchesOwner(MemberScope scope, IReadOnlySet<Guid> selected, Guid? owner) =>
        !owner.HasValue || scope == MemberScope.All || (scope == MemberScope.Selected && selected.Contains(owner.Value));

    public static CashReport Cash(DateOnly? fromDate, DateOnly to, DateOnly referenceDate,
        decimal groupOpening, ReportMember[] members, IReadOnlySet<Guid> selected,
        MemberScope scope, Guid? categoryId, IEnumerable<CashMovement> entries)
    {
        var rows = entries.Where(x => MatchesOwner(scope, selected, x.OwnerUserId)
                && (categoryId is null || x.CategoryId == categoryId))
            .OrderByDescending(x => x.Date).ThenBy(x => x.Id).ToArray();
        DateOnly from = fromDate ?? rows.Where(x => x.Date <= to).Select(x => x.Date).DefaultIfEmpty(to).Min();
        var history = rows.Where(x => x.Date >= from && x.Date <= to).ToArray();
        var period = history.Where(x => x.Realized).ToArray();
        var byOwner = rows.Where(x => x.Realized).ToLookup(x => x.OwnerUserId);
        var periodByOwner = period.ToLookup(x => x.OwnerUserId);
        var totals = new List<MemberTotal>();
        void AddOwner(Guid? id, string name, decimal opening)
        {
            var actuals = periodByOwner[id];
            // Com filtro de categoria não há rateio arbitrário do saldo inicial entre categorias.
            decimal balance = categoryId.HasValue
                ? byOwner[id].Where(x => x.Date <= to).Sum(Net)
                : to >= referenceDate
                    ? opening + byOwner[id].Where(x => x.Date > referenceDate && x.Date <= to).Sum(Net)
                    : opening - byOwner[id].Where(x => x.Date > to && x.Date <= referenceDate).Sum(Net);
            totals.Add(new(id, name, actuals.Where(x => x.Kind == FinancialCategoryKind.Income).Sum(x => x.Amount),
                actuals.Where(x => x.Kind == FinancialCategoryKind.Expense).Sum(x => x.Amount), balance));
        }
        foreach (var member in members.Where(m => MatchesOwner(scope, selected, m.UserId)))
            AddOwner(member.UserId, member.Name, member.OpeningBalance);
        AddOwner(null, "Compartilhado", groupOpening - members.Sum(m => m.OpeningBalance));

        decimal income = totals.Sum(x => x.Income), expense = totals.Sum(x => x.Expense);
        decimal end = totals.Sum(x => x.Balance), start = end - income + expense;
        var monthly = period.ToLookup(x => new DateOnly(x.Date.Year, x.Date.Month, 1));
        var evolution = new List<CashPeriod>();
        decimal running = start;
        for (DateOnly month = new(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
        {
            var actuals = monthly[month];
            decimal incoming = actuals.Where(x => x.Kind == FinancialCategoryKind.Income).Sum(x => x.Amount);
            decimal outgoing = actuals.Where(x => x.Kind == FinancialCategoryKind.Expense).Sum(x => x.Amount);
            running += incoming - outgoing;
            evolution.Add(new(month, incoming, outgoing, running));
        }
        return new(from, to, start, end, income, expense, history, evolution, totals,
            period.GroupBy(x => x.CategoryId).Select(g => new CategoryTotal(g.Key, g.Sum(x => x.Amount)))
                .OrderByDescending(x => x.Total).ToArray());
    }

    private static decimal Net(CashMovement row) => row.Kind == FinancialCategoryKind.Income ? row.Amount : -row.Amount;

    public static FinancialProjectionResponse Simulate(FinancialProjectionResponse baseline,
        decimal incomeChangePercent, decimal expenseChangePercent)
    {
        if (incomeChangePercent == 0 && expenseChangePercent == 0) return baseline;
        var adjusted = new List<FinancialProjectionMonthResponse>(baseline.Periods.Count);
        decimal balance = baseline.Periods[0].StartingBalance;
        foreach (var period in baseline.Periods)
        {
            decimal income = decimal.Round(period.ForecastIncome * (1 + incomeChangePercent / 100), 2,
                MidpointRounding.AwayFromZero);
            decimal expense = decimal.Round(period.ForecastExpenses * (1 + expenseChangePercent / 100), 2,
                MidpointRounding.AwayFromZero);
            decimal end = balance + period.RealizedIncome + income - period.RealizedExpenses - expense;
            adjusted.Add(period with { StartingBalance = balance, ForecastIncome = income,
                ForecastExpenses = expense, ProjectedBalance = end });
            balance = end;
        }
        return baseline with { Periods = adjusted };
    }
}
