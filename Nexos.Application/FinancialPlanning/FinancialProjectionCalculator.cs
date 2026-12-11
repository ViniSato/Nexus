using Nexos.Domain.Entities;
using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

public static class FinancialProjectionCalculator
{
    public const int DefaultMonths = 6;

    public const string EstimateDisclaimer =
        "Estimativa baseada nos lançamentos e recorrências cadastrados; não garante saldos futuros. " +
        "O saldo inicial representa o saldo no fim da data de referência.";

    public static FinancialProjectionResponse Calculate(
        Group group,
        DateOnly asOfDate,
        int months,
        IReadOnlyCollection<Income> incomes,
        IReadOnlyCollection<IncomeRealization> incomeRealizations,
        IReadOnlyCollection<Expense> expenses,
        IReadOnlyCollection<RecurringExpense> recurringExpenses,
        IReadOnlyCollection<IncomeRealization>? allRealizations = null,
        IReadOnlyCollection<Expense>? allExpenses = null)
    {
        if (months is not (3 or 6 or 12))
        {
            throw new ArgumentOutOfRangeException(nameof(months));
        }

        DateOnly firstMonth = FirstOfMonth(asOfDate);
        decimal startingBalance = group.InitialBalance
            + incomeRealizations
                .Where(realization =>
                    realization.ReceivedDate > group.InitialBalanceDate
                    && realization.ReceivedDate < firstMonth)
                .Sum(realization => realization.Amount)
            - expenses
                .Where(expense =>
                    expense.PaidDate.HasValue
                    && expense.PaidDate.Value > group.InitialBalanceDate
                    && expense.PaidDate.Value < firstMonth)
                .Sum(expense => expense.Amount);

        HashSet<(Guid IncomeId, DateOnly OccurrenceDate)> realizedIncomeOccurrences =
            (allRealizations ?? incomeRealizations)
                .Select(realization => (realization.IncomeId, realization.OccurrenceDate))
                .ToHashSet();
        HashSet<(Guid RecurringExpenseId, DateOnly Date)> registeredRecurringExpenses =
            (allExpenses ?? expenses)
                .Where(expense => expense.RecurringExpenseId.HasValue)
                .Select(expense => (expense.RecurringExpenseId!.Value, expense.Date))
                .ToHashSet();

        List<FinancialProjectionMonthResponse> periods = new(months);
        for (int monthOffset = 0; monthOffset < months; monthOffset++)
        {
            DateOnly month = firstMonth.AddMonths(monthOffset);
            DateOnly monthEnd = LastOfMonth(month);
            DateOnly forecastStart = monthOffset == 0 ? asOfDate : month;
            DateOnly realizedStart = group.InitialBalanceDate >= month
                ? group.InitialBalanceDate.AddDays(1)
                : month;
            DateOnly realizedEnd = monthOffset == 0 ? asOfDate : monthEnd;

            decimal realizedIncome = incomeRealizations
                .Where(realization =>
                    realization.ReceivedDate >= realizedStart
                    && realization.ReceivedDate <= realizedEnd)
                .Sum(realization => realization.Amount);
            decimal realizedExpenses = expenses
                .Where(expense =>
                    expense.PaidDate.HasValue
                    && expense.PaidDate.Value >= realizedStart
                    && expense.PaidDate.Value <= realizedEnd)
                .Sum(expense => expense.Amount);

            decimal forecastIncome = incomes
                .SelectMany(income => GetIncomeOccurrences(income, month, monthEnd)
                    .Where(occurrenceDate =>
                        !realizedIncomeOccurrences.Contains((income.Id, occurrenceDate)))
                    .Select(_ => income.Amount))
                .Sum();

            decimal forecastExpenses = expenses
                .Where(expense => !expense.PaidDate.HasValue)
                .Where(expense => monthOffset == 0
                    ? expense.Date <= monthEnd
                    : expense.Date >= month && expense.Date <= monthEnd)
                .Sum(expense => expense.Amount);

            foreach (RecurringExpense recurringExpense in recurringExpenses.Where(item =>
                         item.IsActive))
            {
                forecastExpenses += GetRecurringExpenseOccurrences(
                        recurringExpense,
                        forecastStart,
                        monthEnd)
                    .Where(date =>
                        !registeredRecurringExpenses.Contains((recurringExpense.Id, date)))
                    .Count() * recurringExpense.Amount;
            }

            decimal projectedBalance = startingBalance
                + realizedIncome
                + forecastIncome
                - realizedExpenses
                - forecastExpenses;

            periods.Add(new FinancialProjectionMonthResponse(
                month,
                startingBalance,
                realizedIncome,
                forecastIncome,
                realizedExpenses,
                forecastExpenses,
                projectedBalance));

            startingBalance = projectedBalance;
        }

        return new FinancialProjectionResponse(
            group.Id,
            asOfDate,
            group.InitialBalanceDate,
            group.InitialBalance,
            months,
            true,
            EstimateDisclaimer,
            periods);
    }

    public static bool IsIncomeOccurrence(Income income, DateOnly occurrenceDate)
    {
        if (!income.RecurrencePeriod.HasValue)
        {
            return income.ExpectedDate == occurrenceDate;
        }

        if (!TryGetIntervalMonths(income.RecurrencePeriod.Value, out int intervalMonths))
        {
            return false;
        }

        int monthDifference = GetMonthDifference(income.ExpectedDate, occurrenceDate);
        return monthDifference >= 0
            && monthDifference % intervalMonths == 0
            && income.ExpectedDate.AddMonths(monthDifference) == occurrenceDate;
    }

    public static bool IsRecurringExpenseOccurrence(
        RecurringExpense recurringExpense,
        DateOnly occurrenceDate)
    {
        if (!TryGetIntervalMonths(recurringExpense.RecurrencePeriod, out int intervalMonths))
        {
            return false;
        }

        DateOnly firstOccurrence = GetFirstRecurringExpenseOccurrence(recurringExpense);
        int monthDifference = GetMonthDifference(firstOccurrence, occurrenceDate);
        return monthDifference >= 0
            && monthDifference % intervalMonths == 0
            && GetRecurringExpenseDate(
                occurrenceDate.Year,
                occurrenceDate.Month,
                recurringExpense.DueDay) == occurrenceDate;
    }

    public static IEnumerable<DateOnly> GetIncomeOccurrences(
        Income income,
        DateOnly from,
        DateOnly to)
    {
        if (!income.RecurrencePeriod.HasValue)
        {
            if (income.ExpectedDate >= from && income.ExpectedDate <= to)
            {
                yield return income.ExpectedDate;
            }

            yield break;
        }

        if (!TryGetIntervalMonths(income.RecurrencePeriod.Value, out int intervalMonths)
            || income.ExpectedDate > to)
        {
            yield break;
        }

        int monthDifference = Math.Max(0, GetMonthDifference(income.ExpectedDate, from));
        int occurrenceIndex = (monthDifference + intervalMonths - 1) / intervalMonths;
        DateOnly occurrenceDate = income.ExpectedDate.AddMonths(occurrenceIndex * intervalMonths);

        while (occurrenceDate < from)
        {
            occurrenceIndex++;
            occurrenceDate = income.ExpectedDate.AddMonths(occurrenceIndex * intervalMonths);
        }

        while (occurrenceDate <= to)
        {
            yield return occurrenceDate;
            occurrenceIndex++;
            occurrenceDate = income.ExpectedDate.AddMonths(occurrenceIndex * intervalMonths);
        }
    }

    private static IEnumerable<DateOnly> GetRecurringExpenseOccurrences(
        RecurringExpense recurringExpense,
        DateOnly from,
        DateOnly to)
    {
        if (!TryGetIntervalMonths(recurringExpense.RecurrencePeriod, out int intervalMonths))
        {
            yield break;
        }

        DateOnly firstOccurrence = GetFirstRecurringExpenseOccurrence(recurringExpense);
        if (firstOccurrence > to)
        {
            yield break;
        }

        int monthDifference = Math.Max(0, GetMonthDifference(firstOccurrence, from));
        int occurrenceIndex = (monthDifference + intervalMonths - 1) / intervalMonths;
        DateOnly occurrenceDate = GetRecurringExpenseOccurrenceAt(
            firstOccurrence,
            recurringExpense.DueDay,
            occurrenceIndex,
            intervalMonths);

        while (occurrenceDate < from)
        {
            occurrenceIndex++;
            occurrenceDate = GetRecurringExpenseOccurrenceAt(
                firstOccurrence,
                recurringExpense.DueDay,
                occurrenceIndex,
                intervalMonths);
        }

        while (occurrenceDate <= to)
        {
            yield return occurrenceDate;
            occurrenceIndex++;
            occurrenceDate = GetRecurringExpenseOccurrenceAt(
                firstOccurrence,
                recurringExpense.DueDay,
                occurrenceIndex,
                intervalMonths);
        }
    }

    private static DateOnly GetFirstRecurringExpenseOccurrence(
        RecurringExpense recurringExpense)
    {
        DateOnly occurrence = GetRecurringExpenseDate(
            recurringExpense.StartDate.Year,
            recurringExpense.StartDate.Month,
            recurringExpense.DueDay);

        if (occurrence < recurringExpense.StartDate)
        {
            int intervalMonths = TryGetIntervalMonths(
                recurringExpense.RecurrencePeriod,
                out int months)
                ? months
                : 1;
            DateOnly nextMonth = recurringExpense.StartDate.AddMonths(intervalMonths);
            occurrence = GetRecurringExpenseDate(
                nextMonth.Year,
                nextMonth.Month,
                recurringExpense.DueDay);
        }

        return occurrence;
    }

    private static DateOnly GetRecurringExpenseOccurrenceAt(
        DateOnly firstOccurrence,
        int dueDay,
        int occurrenceIndex,
        int intervalMonths)
    {
        DateOnly month = firstOccurrence.AddMonths(occurrenceIndex * intervalMonths);
        return GetRecurringExpenseDate(month.Year, month.Month, dueDay);
    }

    private static DateOnly GetRecurringExpenseDate(int year, int month, int dueDay) =>
        new(year, month, Math.Min(dueDay, DateTime.DaysInMonth(year, month)));

    private static int GetMonthDifference(DateOnly earlier, DateOnly later) =>
        (later.Year - earlier.Year) * 12 + later.Month - earlier.Month;

    private static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    private static DateOnly LastOfMonth(DateOnly date) =>
        new(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));

    private static bool TryGetIntervalMonths(RecurrencePeriod period, out int months)
    {
        months = period switch
        {
            RecurrencePeriod.Monthly => 1,
            RecurrencePeriod.Quarterly => 3,
            RecurrencePeriod.Yearly => 12,
            _ => 0
        };
        return months != 0;
    }
}
