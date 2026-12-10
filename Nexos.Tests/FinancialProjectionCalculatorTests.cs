using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;

namespace Nexos.Tests;

public sealed class FinancialProjectionCalculatorTests
{
    [Fact]
    public void Calculate_RollsRealizedTransactionsForwardFromBalanceDate()
    {
        DateOnly balanceDate = new(2026, 10, 15);
        DateOnly asOfDate = new(2026, 12, 10);
        Group group = new()
        {
            InitialBalance = 1000m,
            InitialBalanceDate = balanceDate
        };
        Income forecastIncome = new()
        {
            Amount = 80m,
            ExpectedDate = new DateOnly(2026, 12, 20)
        };
        IncomeRealization[] realizedIncomes =
        [
            new()
            {
                IncomeId = Guid.NewGuid(),
                OccurrenceDate = new DateOnly(2026, 11, 15),
                ReceivedDate = new DateOnly(2026, 11, 15),
                Amount = 200m
            },
            new()
            {
                IncomeId = Guid.NewGuid(),
                OccurrenceDate = new DateOnly(2026, 12, 5),
                ReceivedDate = new DateOnly(2026, 12, 5),
                Amount = 50m
            }
        ];
        Expense[] expenses =
        [
            new()
            {
                Amount = 30m,
                Date = new DateOnly(2026, 11, 20),
                PaidDate = new DateOnly(2026, 11, 20)
            },
            new()
            {
                Amount = 10m,
                Date = new DateOnly(2026, 12, 2),
                PaidDate = new DateOnly(2026, 12, 2)
            },
            new()
            {
                Amount = 20m,
                Date = new DateOnly(2026, 12, 25)
            }
        ];

        FinancialProjectionResponse result = FinancialProjectionCalculator.Calculate(
            group,
            asOfDate,
            3,
            [forecastIncome],
            realizedIncomes,
            expenses,
            []);

        FinancialProjectionMonthResponse currentMonth = result.Periods[0];
        Assert.Equal(1170m, currentMonth.StartingBalance);
        Assert.Equal(50m, currentMonth.RealizedIncome);
        Assert.Equal(80m, currentMonth.ForecastIncome);
        Assert.Equal(10m, currentMonth.RealizedExpenses);
        Assert.Equal(20m, currentMonth.ForecastExpenses);
        Assert.Equal(1270m, currentMonth.ProjectedBalance);
        Assert.True(result.IsEstimate);
        Assert.Equal(FinancialProjectionCalculator.EstimateDisclaimer, result.Disclaimer);
    }

    [Fact]
    public void Calculate_DoesNotDuplicateRealizedRecurringOccurrences()
    {
        DateOnly asOfDate = new(2026, 12, 20);
        Guid incomeId = Guid.NewGuid();
        Guid recurringExpenseId = Guid.NewGuid();
        Group group = new()
        {
            InitialBalanceDate = new DateOnly(2026, 12, 1)
        };
        Income recurringIncome = new()
        {
            Id = incomeId,
            Amount = 100m,
            ExpectedDate = asOfDate,
            RecurrencePeriod = RecurrencePeriod.Monthly
        };
        IncomeRealization realization = new()
        {
            IncomeId = incomeId,
            OccurrenceDate = asOfDate,
            ReceivedDate = asOfDate,
            Amount = 90m
        };
        RecurringExpense recurringExpense = new()
        {
            Id = recurringExpenseId,
            Amount = 30m,
            DueDay = 15,
            StartDate = new DateOnly(2026, 12, 1),
            RecurrencePeriod = RecurrencePeriod.Monthly
        };
        Expense registeredOccurrence = new()
        {
            Amount = 30m,
            Date = new DateOnly(2026, 12, 15),
            PaidDate = new DateOnly(2026, 12, 16),
            RecurringExpenseId = recurringExpenseId
        };

        FinancialProjectionResponse result = FinancialProjectionCalculator.Calculate(
            group,
            asOfDate,
            3,
            [recurringIncome],
            [realization],
            [registeredOccurrence],
            [recurringExpense]);

        Assert.Equal(90m, result.Periods[0].RealizedIncome);
        Assert.Equal(0m, result.Periods[0].ForecastIncome);
        Assert.Equal(30m, result.Periods[0].RealizedExpenses);
        Assert.Equal(0m, result.Periods[0].ForecastExpenses);
        Assert.Equal(100m, result.Periods[1].ForecastIncome);
        Assert.Equal(30m, result.Periods[1].ForecastExpenses);
        Assert.Equal(30m, result.Periods[2].ForecastExpenses);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(12)]
    public void Calculate_ReturnsExactlyTheRequestedNumberOfMonths(int months)
    {
        DateOnly asOfDate = new(2026, 12, 10);
        FinancialProjectionResponse result = FinancialProjectionCalculator.Calculate(
            new Group { InitialBalanceDate = asOfDate },
            asOfDate,
            months,
            [],
            [],
            [],
            []);

        Assert.Equal(months, result.Periods.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), result.Periods[0].Month);
        Assert.Equal(
            new DateOnly(2026 + (months - 1 + 11) / 12, (months - 1 + 11) % 12 + 1, 1),
            result.Periods[^1].Month);
    }

    [Fact]
    public void Calculate_HandlesMonthEndAndQuarterlyRecurrenceDates()
    {
        DateOnly asOfDate = new(2026, 2, 1);
        Income quarterlyIncome = new()
        {
            Amount = 100m,
            ExpectedDate = new DateOnly(2026, 1, 31),
            RecurrencePeriod = RecurrencePeriod.Quarterly
        };
        RecurringExpense monthEndExpense = new()
        {
            Amount = 25m,
            StartDate = new DateOnly(2026, 1, 1),
            DueDay = 31,
            RecurrencePeriod = RecurrencePeriod.Monthly
        };

        FinancialProjectionResponse result = FinancialProjectionCalculator.Calculate(
            new Group { InitialBalanceDate = asOfDate },
            asOfDate,
            3,
            [quarterlyIncome],
            [],
            [],
            [monthEndExpense]);

        Assert.Equal(25m, result.Periods[0].ForecastExpenses);
        Assert.Equal(25m, result.Periods[1].ForecastExpenses);
        Assert.Equal(25m, result.Periods[2].ForecastExpenses);
        Assert.Equal(100m, result.Periods.Sum(period => period.ForecastIncome));
        Assert.True(FinancialProjectionCalculator.IsIncomeOccurrence(
            quarterlyIncome,
            new DateOnly(2026, 4, 30)));
        Assert.False(FinancialProjectionCalculator.IsIncomeOccurrence(
            quarterlyIncome,
            new DateOnly(2026, 3, 31)));
    }

    [Theory]
    [InlineData(RecurrencePeriod.Monthly, 12)]
    [InlineData(RecurrencePeriod.Quarterly, 4)]
    [InlineData(RecurrencePeriod.Yearly, 1)]
    public void Calculate_ExpandsRecurringIncomeAtItsConfiguredFrequency(
        RecurrencePeriod recurrencePeriod,
        int expectedOccurrences)
    {
        DateOnly asOfDate = new(2026, 12, 10);
        Income income = new()
        {
            Amount = 75m,
            ExpectedDate = asOfDate,
            RecurrencePeriod = recurrencePeriod
        };

        FinancialProjectionResponse result = FinancialProjectionCalculator.Calculate(
            new Group { InitialBalanceDate = asOfDate },
            asOfDate,
            12,
            [income],
            [],
            [],
            []);

        Assert.Equal(75m * expectedOccurrences, result.Periods.Sum(period => period.ForecastIncome));
    }
}
