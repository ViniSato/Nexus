using Microsoft.EntityFrameworkCore;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;
using Nexos.Infrastructure.Persistence;
using Npgsql;

namespace Nexos.Infrastructure.Categories;

internal static class FinancialClassification
{
    public static Task<bool> IsMemberAsync(NexosDbContext db, Guid groupId, Guid userId, CancellationToken ct) =>
        db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

    public static async Task<FinancialCategory?> ResolveAsync(
        NexosDbContext db, Guid groupId, FinancialCategoryKind kind, Guid? id, string? legacyName, CancellationToken ct)
    {
        var categories = db.FinancialCategories.Where(c => c.GroupId == groupId && c.Kind == kind);
        if (id.HasValue)
            return await categories.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (string.IsNullOrWhiteSpace(legacyName))
            return null;

        var candidate = new FinancialCategory { GroupId = groupId, Kind = kind, Name = legacyName };
        var existing = await categories.SingleOrDefaultAsync(c => c.NormalizedName == candidate.NormalizedName, ct);
        if (existing is not null)
            return existing;

        // Old clients submit free text. Turn it into a real group category in the same save.
        db.FinancialCategories.Add(candidate);
        return candidate;
    }

    public static bool IsUniqueViolation(DbUpdateException error) =>
        error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    public static bool IsForeignKeyViolation(DbUpdateException error) =>
        error.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation };
}
