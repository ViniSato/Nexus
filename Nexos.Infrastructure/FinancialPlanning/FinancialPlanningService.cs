using Microsoft.EntityFrameworkCore;
using Nexos.Application.FinancialPlanning;
using Nexos.Application.Validation;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;
using Nexos.Infrastructure.Categories;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.FinancialPlanning;

internal sealed class FinancialPlanningService(
    NexosDbContext dbContext,
    FinancialProjectionDataLoader projectionDataLoader)
    : IFinancialPlanningService
{
    public async Task<FinancialOperationResult<IncomeResponse>> CreateIncomeAsync(
        Guid userId,
        CreateIncomeRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsValidRecurrence(request.RecurrencePeriod))
        {
            return FinancialOperationResult<IncomeResponse>.Failure(
                FinancialOperationError.InvalidRecurrence);
        }

        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.Group, request.GroupId, cancellationToken);
        if (!await IsGroupMemberAsync(userId, request.GroupId, cancellationToken))
        {
            return FinancialOperationResult<IncomeResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        if (!await IsValidOwnerAsync(request.OwnerUserId, request.GroupId, cancellationToken))
            return FinancialOperationResult<IncomeResponse>.Failure(FinancialOperationError.InvalidOwner);
        var category = await FinancialClassification.ResolveAsync(dbContext, request.GroupId,
            FinancialCategoryKind.Income, request.CategoryId, "Outros", cancellationToken);
        if (category is null)
            return FinancialOperationResult<IncomeResponse>.Failure(FinancialOperationError.InvalidCategory);

        Income income = new()
        {
            Description = request.Description.Trim(),
            Amount = request.Amount,
            ExpectedDate = request.ExpectedDate,
            RecurrencePeriod = request.RecurrencePeriod,
            UserId = userId,
            CategoryId = category.Id,
            OwnerUserId = request.OwnerUserId,
            GroupId = request.GroupId
        };

        dbContext.Incomes.Add(income);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<IncomeResponse>.Success(ToResponse(income));
    }

    public async Task<IReadOnlyList<IncomeResponse>> GetIncomesAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await GetVisibleIncomes(userId)
            .AsNoTracking()
            .OrderBy(income => income.ExpectedDate)
            .ThenBy(income => income.Id)
            .Select(income => new IncomeResponse(
                income.Id,
                income.Description,
                income.Amount,
                income.ExpectedDate,
                income.UserId,
                income.GroupId,
                income.RecurrencePeriod,
                income.CategoryId,
                income.OwnerUserId))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<FinancialOperationResult<IncomeResponse>> UpdateIncomeAsync(
        Guid userId,
        Guid incomeId,
        UpdateIncomeRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsValidRecurrence(request.RecurrencePeriod))
        {
            return FinancialOperationResult<IncomeResponse>.Failure(
                FinancialOperationError.InvalidRecurrence);
        }

        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.Income, incomeId, cancellationToken);
        Income? income = await GetVisibleIncomes(userId)
            .SingleOrDefaultAsync(item => item.Id == incomeId, cancellationToken);
        if (income is null)
        {
            return FinancialOperationResult<IncomeResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        if ((request.ExpectedDate != income.ExpectedDate || request.RecurrencePeriod != income.RecurrencePeriod)
            && await dbContext.IncomeRealizations.AnyAsync(r => r.IncomeId == incomeId, cancellationToken))
            return FinancialOperationResult<IncomeResponse>.Failure(FinancialOperationError.SettledSchedule);

        Guid? owner = request.HasOwnerUserId ? request.OwnerUserId : income.OwnerUserId;
        if (!await IsValidOwnerAsync(owner, income.GroupId, cancellationToken))
            return FinancialOperationResult<IncomeResponse>.Failure(FinancialOperationError.InvalidOwner);
        var category = await FinancialClassification.ResolveAsync(dbContext, income.GroupId,
            FinancialCategoryKind.Income, request.CategoryId ?? income.CategoryId, null, cancellationToken);
        if (category is null)
            return FinancialOperationResult<IncomeResponse>.Failure(FinancialOperationError.InvalidCategory);

        income.OwnerUserId = owner;
        income.CategoryId = category.Id;
        income.Description = request.Description.Trim();
        income.Amount = request.Amount;
        income.ExpectedDate = request.ExpectedDate;
        income.RecurrencePeriod = request.RecurrencePeriod;

        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<IncomeResponse>.Success(ToResponse(income));
    }

    public async Task<FinancialOperationResult<bool>> DeleteIncomeAsync(
        Guid userId,
        Guid incomeId,
        CancellationToken cancellationToken)
    {
        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.Income, incomeId, cancellationToken);
        Income? income = await GetVisibleIncomes(userId)
            .SingleOrDefaultAsync(item => item.Id == incomeId, cancellationToken);
        if (income is null)
        {
            return FinancialOperationResult<bool>.Failure(FinancialOperationError.NotFound);
        }

        bool hasRealizations = await dbContext.IncomeRealizations
            .AnyAsync(item => item.IncomeId == incomeId, cancellationToken);
        if (hasRealizations)
        {
            return FinancialOperationResult<bool>.Failure(
                FinancialOperationError.IncomeHasRealizations);
        }

        dbContext.Incomes.Remove(income);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<bool>.Success(true);
    }

    public async Task<FinancialOperationResult<IncomeRealizationResponse>>
        CreateIncomeRealizationAsync(
            Guid userId,
            Guid incomeId,
            CreateIncomeRealizationRequest request,
            CancellationToken cancellationToken)
    {
        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.Income, incomeId, cancellationToken);
        Income? income = await GetVisibleIncomes(userId)
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == incomeId, cancellationToken);
        if (income is null)
        {
            return FinancialOperationResult<IncomeRealizationResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        var category = await FinancialClassification.ResolveAsync(dbContext, income.GroupId,
            FinancialCategoryKind.Income, request.CategoryId ?? income.CategoryId, null, cancellationToken);
        if (category is null)
            return FinancialOperationResult<IncomeRealizationResponse>.Failure(FinancialOperationError.InvalidCategory);
        Guid? owner = request.HasOwnerUserId ? request.OwnerUserId : income.OwnerUserId;
        if (!await IsValidOwnerAsync(owner, income.GroupId, cancellationToken))
            return FinancialOperationResult<IncomeRealizationResponse>.Failure(FinancialOperationError.InvalidOwner);

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.ReceivedDate > today
            || !FinancialProjectionCalculator.IsIncomeOccurrence(income, request.OccurrenceDate))
        {
            return FinancialOperationResult<IncomeRealizationResponse>.Failure(
                FinancialOperationError.InvalidOccurrenceDate);
        }

        bool alreadyReceived = await dbContext.IncomeRealizations
            .AnyAsync(
                item => item.IncomeId == incomeId
                    && item.OccurrenceDate == request.OccurrenceDate,
                cancellationToken);
        if (alreadyReceived)
        {
            return FinancialOperationResult<IncomeRealizationResponse>.Failure(
                FinancialOperationError.DuplicateOccurrence);
        }

        IncomeRealization realization = new()
        {
            IncomeId = incomeId,
            CategoryId = category.Id,
            OwnerUserId = owner,
            Description = income.Description,
            OccurrenceDate = request.OccurrenceDate,
            ReceivedDate = request.ReceivedDate,
            Amount = request.Amount
        };
        dbContext.IncomeRealizations.Add(realization);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<IncomeRealizationResponse>.Success(
            ToResponse(realization));
    }

    public async Task<FinancialOperationResult<IReadOnlyList<IncomeRealizationResponse>>>
        GetIncomeRealizationsAsync(
            Guid userId,
            Guid incomeId,
            CancellationToken cancellationToken)
    {
        bool canViewIncome = await GetVisibleIncomes(userId)
            .AnyAsync(income => income.Id == incomeId, cancellationToken);
        if (!canViewIncome)
        {
            return FinancialOperationResult<IReadOnlyList<IncomeRealizationResponse>>.Failure(
                FinancialOperationError.NotFound);
        }

        IncomeRealizationResponse[] realizations = await dbContext.IncomeRealizations
            .AsNoTracking()
            .Where(item => item.IncomeId == incomeId)
            .OrderBy(item => item.OccurrenceDate)
            .Select(item => new IncomeRealizationResponse(
                item.Id,
                item.IncomeId,
                item.OccurrenceDate,
                item.ReceivedDate,
                item.Amount,
                item.CategoryId,
                item.OwnerUserId,
                item.Description))
            .ToArrayAsync(cancellationToken);

        return FinancialOperationResult<IReadOnlyList<IncomeRealizationResponse>>.Success(
            realizations);
    }

    public async Task<FinancialOperationResult<RecurringExpenseResponse>>
        CreateRecurringExpenseAsync(
            Guid userId,
            CreateRecurringExpenseRequest request,
            CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.RecurrencePeriod))
        {
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(
                FinancialOperationError.InvalidRecurrence);
        }

        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.Group, request.GroupId, cancellationToken);
        if (!await IsGroupMemberAsync(userId, request.GroupId, cancellationToken))
        {
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        if (!await IsValidOwnerAsync(request.OwnerUserId, request.GroupId, cancellationToken))
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(FinancialOperationError.InvalidOwner);
        var category = await FinancialClassification.ResolveAsync(dbContext, request.GroupId,
            FinancialCategoryKind.Expense, request.CategoryId, request.Category, cancellationToken);
        if (category is null)
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(FinancialOperationError.InvalidCategory);

        RecurringExpense recurringExpense = new()
        {
            Description = request.Description.Trim(),
            Amount = request.Amount,
            Category = category.Name,
            CategoryId = category.Id,
            OwnerUserId = request.OwnerUserId,
            DueDay = request.DueDay,
            StartDate = request.StartDate,
            RecurrencePeriod = request.RecurrencePeriod,
            IsActive = request.IsActive,
            GroupId = request.GroupId
        };

        dbContext.RecurringExpenses.Add(recurringExpense);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<RecurringExpenseResponse>.Success(
            ToResponse(recurringExpense));
    }

    public async Task<IReadOnlyList<RecurringExpenseResponse>> GetRecurringExpensesAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await GetVisibleRecurringExpenses(userId)
            .AsNoTracking()
            .OrderBy(item => item.Description)
            .ThenBy(item => item.Id)
            .Select(item => new RecurringExpenseResponse(
                item.Id,
                item.Description,
                item.Amount,
                item.Category,
                item.DueDay,
                item.StartDate,
                item.RecurrencePeriod,
                item.IsActive,
                item.GroupId,
                item.CategoryId,
                item.OwnerUserId))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<FinancialOperationResult<RecurringExpenseResponse>>
        UpdateRecurringExpenseAsync(
            Guid userId,
            Guid recurringExpenseId,
            UpdateRecurringExpenseRequest request,
            CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.RecurrencePeriod))
        {
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(
                FinancialOperationError.InvalidRecurrence);
        }

        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.RecurringExpense, recurringExpenseId, cancellationToken);
        RecurringExpense? recurringExpense = await GetVisibleRecurringExpenses(userId)
            .SingleOrDefaultAsync(item => item.Id == recurringExpenseId, cancellationToken);
        if (recurringExpense is null)
        {
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        if ((request.DueDay != recurringExpense.DueDay || request.StartDate != recurringExpense.StartDate
                || request.RecurrencePeriod != recurringExpense.RecurrencePeriod)
            && await dbContext.Expenses.AnyAsync(e => e.RecurringExpenseId == recurringExpenseId, cancellationToken))
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(FinancialOperationError.SettledSchedule);

        Guid? owner = request.HasOwnerUserId ? request.OwnerUserId : recurringExpense.OwnerUserId;
        if (!await IsValidOwnerAsync(owner, recurringExpense.GroupId, cancellationToken))
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(FinancialOperationError.InvalidOwner);
        var category = await FinancialClassification.ResolveAsync(dbContext, recurringExpense.GroupId, FinancialCategoryKind.Expense,
            request.CategoryId ?? (request.Category is null ? recurringExpense.CategoryId : null), request.Category, cancellationToken);
        if (category is null)
            return FinancialOperationResult<RecurringExpenseResponse>.Failure(FinancialOperationError.InvalidCategory);

        recurringExpense.Description = request.Description.Trim();
        recurringExpense.Amount = request.Amount;
        recurringExpense.Category = category.Name;
        recurringExpense.CategoryId = category.Id;
        recurringExpense.OwnerUserId = owner;
        recurringExpense.DueDay = request.DueDay;
        recurringExpense.StartDate = request.StartDate;
        recurringExpense.RecurrencePeriod = request.RecurrencePeriod;
        recurringExpense.IsActive = request.IsActive;

        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<RecurringExpenseResponse>.Success(
            ToResponse(recurringExpense));
    }

    public async Task<FinancialOperationResult<bool>> DeleteRecurringExpenseAsync(
        Guid userId,
        Guid recurringExpenseId,
        CancellationToken cancellationToken)
    {
        await using var tx = await FinancialWrite.BeginAsync(
            dbContext, userId, FinancialResource.RecurringExpense, recurringExpenseId, cancellationToken);
        RecurringExpense? recurringExpense = await GetVisibleRecurringExpenses(userId)
            .SingleOrDefaultAsync(item => item.Id == recurringExpenseId, cancellationToken);
        if (recurringExpense is null)
        {
            return FinancialOperationResult<bool>.Failure(FinancialOperationError.NotFound);
        }

        dbContext.RecurringExpenses.Remove(recurringExpense);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<bool>.Success(true);
    }

    public async Task<FinancialOperationResult<FinancialSettingsResponse>>
        UpdateFinancialSettingsAsync(
            Guid userId,
            Guid groupId,
            UpdateFinancialSettingsRequest request,
            CancellationToken cancellationToken)
    {
        if (request.InitialBalanceDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return FinancialOperationResult<FinancialSettingsResponse>.Failure(
                FinancialOperationError.InvalidDate);
        }

        await using var tx = await FinancialWrite.BeginAsync(dbContext, userId, FinancialResource.Group, groupId, cancellationToken);
        Group? group = await GetVisibleGroups(userId).Include(g => g.Members)
            .SingleOrDefaultAsync(item => item.Id == groupId, cancellationToken);
        if (group is null)
        {
            return FinancialOperationResult<FinancialSettingsResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        if (request.MemberBalances is not null || request.SharedOpeningBalance.HasValue)
        {
            if (request.MemberBalances is not { } balances || request.SharedOpeningBalance is not decimal shared
                || !FinancialBalanceAttribute.IsValidAmount(shared) || balances.Count != group.Members.Count
                || balances.Any(b => b is null || !FinancialBalanceAttribute.IsValidAmount(b.Amount))
                || !balances.Select(b => b.UserId).ToHashSet().SetEquals(group.Members.Select(m => m.UserId))
                || balances.Sum(b => b.Amount) + shared != request.InitialBalance)
                return FinancialOperationResult<FinancialSettingsResponse>.Failure(FinancialOperationError.InvalidAllocations);

            var amounts = balances.ToDictionary(b => b.UserId, b => b.Amount);
            foreach (var member in group.Members) member.OpeningBalance = amounts[member.UserId];
        }

        group.InitialBalance = request.InitialBalance;
        group.InitialBalanceDate = request.InitialBalanceDate;

        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return FinancialOperationResult<FinancialSettingsResponse>.Success(
            new FinancialSettingsResponse(
                group.Id,
                group.InitialBalance,
                group.InitialBalanceDate,
                group.InitialBalance - group.Members.Sum(m => m.OpeningBalance)));
    }

    public async Task<FinancialOperationResult<FinancialProjectionResponse>> GetProjectionAsync(
        Guid userId,
        Guid groupId,
        int months,
        CancellationToken cancellationToken)
    {
        if (months is not (3 or 6 or 12))
        {
            return FinancialOperationResult<FinancialProjectionResponse>.Failure(
                FinancialOperationError.InvalidProjectionPeriod);
        }

        FinancialProjectionData? data = await projectionDataLoader.LoadForMemberAsync(
            userId,
            groupId,
            cancellationToken);
        if (data is null)
        {
            return FinancialOperationResult<FinancialProjectionResponse>.Failure(
                FinancialOperationError.NotFound);
        }

        FinancialProjectionResponse projection = FinancialProjectionCalculator.Calculate(
            data.Group,
            DateOnly.FromDateTime(DateTime.UtcNow),
            months,
            data.Incomes,
            data.IncomeRealizations,
            data.Expenses,
            data.RecurringExpenses);

        return FinancialOperationResult<FinancialProjectionResponse>.Success(projection);
    }

    private IQueryable<Income> GetVisibleIncomes(Guid userId) =>
        dbContext.Incomes.Where(income =>
            dbContext.GroupMembers.Any(member =>
                member.GroupId == income.GroupId && member.UserId == userId));

    private IQueryable<RecurringExpense> GetVisibleRecurringExpenses(Guid userId) =>
        dbContext.RecurringExpenses.Where(expense =>
            dbContext.GroupMembers.Any(member =>
                member.GroupId == expense.GroupId && member.UserId == userId));

    private IQueryable<Group> GetVisibleGroups(Guid userId) =>
        dbContext.Groups.Where(group =>
            dbContext.GroupMembers.Any(member =>
                member.GroupId == group.Id && member.UserId == userId));

    private Task<bool> IsGroupMemberAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken) =>
        dbContext.GroupMembers.AnyAsync(
            member => member.UserId == userId && member.GroupId == groupId,
            cancellationToken);

    private static bool IsValidRecurrence(RecurrencePeriod? recurrencePeriod) =>
        !recurrencePeriod.HasValue || Enum.IsDefined(recurrencePeriod.Value);

    private Task<bool> IsValidOwnerAsync(Guid? owner, Guid groupId, CancellationToken ct) =>
        owner.HasValue ? IsGroupMemberAsync(owner.Value, groupId, ct) : Task.FromResult(true);

    private static IncomeResponse ToResponse(Income income) =>
        new(
            income.Id,
            income.Description,
            income.Amount,
            income.ExpectedDate,
            income.UserId,
            income.GroupId,
            income.RecurrencePeriod,
            income.CategoryId,
            income.OwnerUserId);

    private static IncomeRealizationResponse ToResponse(IncomeRealization realization) =>
        new(
            realization.Id,
            realization.IncomeId,
            realization.OccurrenceDate,
            realization.ReceivedDate,
            realization.Amount,
            realization.CategoryId,
            realization.OwnerUserId,
            realization.Description);

    private static RecurringExpenseResponse ToResponse(RecurringExpense expense) =>
        new(
            expense.Id,
            expense.Description,
            expense.Amount,
            expense.Category,
            expense.DueDay,
            expense.StartDate,
            expense.RecurrencePeriod,
            expense.IsActive,
            expense.GroupId,
            expense.CategoryId,
            expense.OwnerUserId);
}
