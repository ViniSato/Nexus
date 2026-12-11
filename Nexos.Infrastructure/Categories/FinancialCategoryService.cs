using Microsoft.EntityFrameworkCore;
using Nexos.Application.Categories;
using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.Categories;

internal sealed class FinancialCategoryService(NexosDbContext db) : IFinancialCategoryService
{
    public async Task<IReadOnlyList<FinancialCategoryResponse>?> ListAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        if (!await FinancialClassification.IsMemberAsync(db, groupId, userId, ct))
            return null;

        return await db.FinancialCategories.AsNoTracking().Where(c => c.GroupId == groupId)
            .OrderBy(c => c.Kind).ThenBy(c => c.Name)
            .Select(c => new FinancialCategoryResponse(c.Id, c.Name, c.Kind, c.IsPredefined)).ToArrayAsync(ct);
    }

    public async Task<FinancialOperationResult<FinancialCategoryResponse>> CreateAsync(
        Guid userId, Guid groupId, CreateFinancialCategoryRequest request, CancellationToken ct)
    {
        await using var tx = await FinancialWrite.BeginAsync(db, userId, FinancialResource.Group, groupId, ct);
        if (!await FinancialClassification.IsMemberAsync(db, groupId, userId, ct))
            return Failure(FinancialOperationError.NotFound);

        var category = new FinancialCategory { GroupId = groupId, Kind = request.Kind, Name = request.Name };
        if (await HasDuplicateAsync(category, category.NormalizedName, ct))
            return Failure(FinancialOperationError.DuplicateCategory);

        db.FinancialCategories.Add(category);
        var result = await SaveAsync(category, ct);
        if (result.Succeeded) await tx.CommitAsync(ct);
        return result;
    }

    public async Task<FinancialOperationResult<FinancialCategoryResponse>> RenameAsync(
        Guid userId, Guid groupId, Guid id, UpdateFinancialCategoryRequest request, CancellationToken ct)
    {
        await using var tx = await FinancialWrite.BeginAsync(db, userId, FinancialResource.Group, groupId, ct);
        var category = await FindVisibleAsync(userId, groupId, id, ct);
        if (category is null) return Failure(FinancialOperationError.NotFound);
        if (category.IsPredefined) return Failure(FinancialOperationError.PredefinedCategory);

        var name = FinancialCategory.CleanName(request.Name);
        if (await HasDuplicateAsync(category, name.ToUpperInvariant(), ct))
            return Failure(FinancialOperationError.DuplicateCategory);

        category.Name = name;
        var result = await SaveAsync(category, ct);
        if (!result.Succeeded) return result;

        // Keep the text labels consumed by legacy expense clients consistent with the catalog.
        if (category.Kind == FinancialCategoryKind.Expense)
        {
            await db.Expenses.Where(e => e.CategoryId == category.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.Category, category.Name), ct);
            await db.RecurringExpenses.Where(e => e.CategoryId == category.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.Category, category.Name), ct);
        }
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<FinancialOperationResult<bool>> DeleteAsync(Guid userId, Guid groupId, Guid id, CancellationToken ct)
    {
        await using var tx = await FinancialWrite.BeginAsync(db, userId, FinancialResource.Group, groupId, ct);
        var category = await FindVisibleAsync(userId, groupId, id, ct);
        if (category is null) return FinancialOperationResult<bool>.Failure(FinancialOperationError.NotFound);
        if (category.IsPredefined) return FinancialOperationResult<bool>.Failure(FinancialOperationError.PredefinedCategory);

        if (await db.Expenses.AnyAsync(e => e.CategoryId == id, ct)
            || await db.RecurringExpenses.AnyAsync(e => e.CategoryId == id, ct)
            || await db.Incomes.AnyAsync(i => i.CategoryId == id, ct)
            || await db.IncomeRealizations.AnyAsync(r => r.CategoryId == id, ct))
            return FinancialOperationResult<bool>.Failure(FinancialOperationError.CategoryInUse);

        db.FinancialCategories.Remove(category);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (FinancialClassification.IsForeignKeyViolation(e))
        {
            return FinancialOperationResult<bool>.Failure(FinancialOperationError.CategoryInUse);
        }
        await tx.CommitAsync(ct);
        return FinancialOperationResult<bool>.Success(true);
    }

    private Task<FinancialCategory?> FindVisibleAsync(Guid userId, Guid groupId, Guid id, CancellationToken ct) =>
        db.FinancialCategories.SingleOrDefaultAsync(c => c.Id == id && c.GroupId == groupId &&
            db.GroupMembers.Any(m => m.GroupId == c.GroupId && m.UserId == userId), ct);

    private Task<bool> HasDuplicateAsync(FinancialCategory category, string normalizedName, CancellationToken ct) =>
        db.FinancialCategories.AnyAsync(c => c.GroupId == category.GroupId && c.Kind == category.Kind
            && c.NormalizedName == normalizedName && c.Id != category.Id, ct);

    private async Task<FinancialOperationResult<FinancialCategoryResponse>> SaveAsync(FinancialCategory category, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (FinancialClassification.IsUniqueViolation(e))
        {
            return Failure(FinancialOperationError.DuplicateCategory);
        }
        return FinancialOperationResult<FinancialCategoryResponse>.Success(
            new FinancialCategoryResponse(category.Id, category.Name, category.Kind, category.IsPredefined));
    }

    private static FinancialOperationResult<FinancialCategoryResponse> Failure(FinancialOperationError error) =>
        FinancialOperationResult<FinancialCategoryResponse>.Failure(error);
}
