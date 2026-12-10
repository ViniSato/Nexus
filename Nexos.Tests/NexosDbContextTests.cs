using Microsoft.EntityFrameworkCore;
using Nexos.Domain.Entities;
using Nexos.Infrastructure.Identity;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Tests;

public sealed class NexosDbContextTests
{
    [Fact]
    public void FinancialAmounts_UsePrecisionOfEighteenAndTwo()
    {
        using NexosDbContext context = CreateContext();

        AssertMoneyPrecision<Group>(context, nameof(Group.InitialBalance));
        AssertMoneyPrecision<Expense>(context, nameof(Expense.Amount));
        AssertMoneyPrecision<Income>(context, nameof(Income.Amount));
        AssertMoneyPrecision<RecurringExpense>(context, nameof(RecurringExpense.Amount));
    }

    [Fact]
    public void UserOwnedRecords_ReferenceIdentityUsers()
    {
        using NexosDbContext context = CreateContext();

        AssertUserForeignKey<GroupMember>(context);
        AssertUserForeignKey<Expense>(context);
        AssertUserForeignKey<Income>(context);
    }

    [Fact]
    public void GroupMembers_CannotBelongToTheSameGroupMoreThanOnce()
    {
        using NexosDbContext context = CreateContext();

        var groupMember = context.Model.FindEntityType(typeof(GroupMember))!;

        Assert.Contains(
            groupMember.GetIndexes(),
            index => index.IsUnique
                && index.Properties.Select(property => property.Name)
                    .SequenceEqual([nameof(GroupMember.GroupId), nameof(GroupMember.UserId)]));
    }

    private static NexosDbContext CreateContext()
    {
        DbContextOptions<NexosDbContext> options = new DbContextOptionsBuilder<NexosDbContext>()
            .UseNpgsql("Host=localhost;Database=nexos_tests;Username=nexos;Password=nexos")
            .Options;

        return new NexosDbContext(options);
    }

    private static void AssertMoneyPrecision<TEntity>(NexosDbContext context, string propertyName)
        where TEntity : class
    {
        var property = context.Model.FindEntityType(typeof(TEntity))!.FindProperty(propertyName)!;

        Assert.Equal(18, property.GetPrecision());
        Assert.Equal(2, property.GetScale());
    }

    private static void AssertUserForeignKey<TEntity>(NexosDbContext context)
        where TEntity : class
    {
        var entity = context.Model.FindEntityType(typeof(TEntity))!;

        Assert.Contains(
            entity.GetForeignKeys(),
            foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(ApplicationUser)
                && foreignKey.Properties.Any(property => property.Name == "UserId"));
    }
}
