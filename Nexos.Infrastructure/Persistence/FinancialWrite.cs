using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Nexos.Infrastructure.Persistence;

internal enum FinancialResource { Group, Expense, Income, RecurringExpense }

internal static class FinancialWrite
{
    // Classification edits, occurrence checks and opening allocations must see a consistent
    // group even when two members submit at once. Lock only the household being changed.
    public static async Task<IDbContextTransaction> BeginAsync(
        NexosDbContext db, Guid userId, FinancialResource resource, Guid id, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
        {
            const string prefix = """
                SELECT 1 FROM groups g JOIN group_members m ON m."GroupId" = g."Id"
                WHERE m."UserId" = {1} AND g."Id" =
                """ + " ";
            const string suffix = " FOR UPDATE OF g";
            string query = resource switch
            {
                FinancialResource.Group => prefix + "{0}" + suffix,
                FinancialResource.Expense => prefix + """(SELECT "GroupId" FROM expenses WHERE "Id" = {0})""" + suffix,
                FinancialResource.Income => prefix + """(SELECT "GroupId" FROM incomes WHERE "Id" = {0})""" + suffix,
                FinancialResource.RecurringExpense => prefix + """(SELECT "GroupId" FROM recurring_expenses WHERE "Id" = {0})""" + suffix,
                _ => throw new ArgumentOutOfRangeException(nameof(resource))
            };
            try
            {
                await db.Database.ExecuteSqlRawAsync(query, [id, userId], ct);
            }
            catch
            {
                await transaction.DisposeAsync();
                throw;
            }
        }
        return transaction;
    }
}
