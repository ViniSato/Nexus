using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;

namespace Nexos.Tests;

public sealed class FinancialReportTests
{
    [Theory]
    [InlineData(MemberScope.All, 0, 130, 170)]
    [InlineData(MemberScope.Selected, 1, 120, 110)]
    [InlineData(MemberScope.Selected, 2, 130, 170)]
    [InlineData(MemberScope.Shared, 0, 100, -70)]
    public void Cash_IncludesSharedOnlyOnceAndReconcilesOpeningAllocations(MemberScope scope,
        int selectedCount, int expectedExpenses, int expectedBalance)
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), category = Guid.NewGuid();
        DateOnly day = new(2026, 8, 15);
        ReportMember[] members = [new(a, "A", 200), new(b, "B", 70)];
        var report = FinancialReportCalculator.Cash(day, day, day.AddDays(-1), 300, members,
            members.Take(selectedCount).Select(m => m.UserId).ToHashSet(), scope, null, [
                new(Guid.NewGuid(), day, FinancialCategoryKind.Expense, "Casa", category, null, 100),
                new(Guid.NewGuid(), day, FinancialCategoryKind.Expense, "A", category, a, 20),
                new(Guid.NewGuid(), day, FinancialCategoryKind.Expense, "B", category, b, 10),
                new(Guid.NewGuid(), day, FinancialCategoryKind.Expense, "Ainda não pago", category, null, 500, false)
            ]);
        Assert.Equal(expectedExpenses, report.Expense);
        Assert.Equal(expectedBalance, report.Balance);
        Assert.Equal(-70, report.Comparison.Single(x => x.UserId is null).Balance);
        Assert.Equal(report.Balance, report.Comparison.Sum(x => x.Balance));
        Assert.Equal(report.Expense, Assert.Single(report.Distribution).Total);
        Assert.Equal(report.Balance, Assert.Single(report.Evolution).Balance);
        Assert.Single(report.Movements, x => !x.Realized);
    }

    [Fact]
    public void CategoryFilter_PreservesEarlierCashButDoesNotAllocateAnOpeningBalance()
    {
        Guid category = Guid.NewGuid();
        DateOnly day = new(2026, 8, 15);
        var report = FinancialReportCalculator.Cash(day, day, day.AddDays(-2), 1000, [], new HashSet<Guid>(),
            MemberScope.All, category, [
                new(Guid.NewGuid(), day.AddDays(-1), FinancialCategoryKind.Income, "Recebido ontem", category, null, 40),
                new(Guid.NewGuid(), day, FinancialCategoryKind.Income, "Hoje", category, null, 20),
                new(Guid.NewGuid(), day, FinancialCategoryKind.Income, "Outra categoria", Guid.NewGuid(), null, 70)
            ]);
        Assert.Equal(40m, report.StartingBalance);
        Assert.Equal(60m, report.Balance);
        Assert.Equal(20m, report.Income);
        Assert.Single(report.Movements);
    }

    [Fact]
    public void FilteredProjection_DoesNotForecastSettledOccurrencesOutsideSelection()
    {
        DateOnly day = new(2026, 1, 5);
        var income = new Income { Amount = 100, ExpectedDate = day, RecurrencePeriod = RecurrencePeriod.Monthly };
        var rule = new RecurringExpense { Amount = 25, StartDate = day, DueDay = 5, IsActive = true,
            RecurrencePeriod = RecurrencePeriod.Monthly };
        var baseline = FinancialProjectionCalculator.Calculate(new Group { InitialBalance = 50,
                InitialBalanceDate = day.AddDays(-1) }, day, 3, [income], [], [], [rule],
            [new IncomeRealization { IncomeId = income.Id, OccurrenceDate = day }],
            [new Expense { RecurringExpenseId = rule.Id, Date = day }]);
        var scenario = FinancialReportCalculator.Simulate(baseline, -100, 100);
        Assert.Equal(50m, baseline.Periods[0].ProjectedBalance);
        Assert.Equal(125m, baseline.Periods[1].ProjectedBalance);
        Assert.Equal(0m, scenario.Periods[1].ProjectedBalance);
        Assert.Equal(-50m, scenario.Periods[2].ProjectedBalance);
        Assert.True(FinancialProjectionCalculator.IsRecurringExpenseOccurrence(rule, day.AddMonths(1)));
        Assert.False(FinancialProjectionCalculator.IsRecurringExpenseOccurrence(rule, day.AddMonths(1).AddDays(1)));
    }
}
