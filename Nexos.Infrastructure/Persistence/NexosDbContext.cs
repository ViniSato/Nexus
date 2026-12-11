using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;
using Nexos.Infrastructure.Identity;

namespace Nexos.Infrastructure.Persistence;

public sealed class NexosDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public NexosDbContext(DbContextOptions<NexosDbContext> options)
        : base(options)
    {
    }

    public DbSet<Group> Groups => Set<Group>();

    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    public DbSet<FinancialCategory> FinancialCategories => Set<FinancialCategory>();

    public DbSet<GroupInvitation> GroupInvitations => Set<GroupInvitation>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<Event> Events => Set<Event>();

    public DbSet<Income> Incomes => Set<Income>();

    public DbSet<IncomeRealization> IncomeRealizations => Set<IncomeRealization>();

    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(user => user.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Entity<Group>(entity =>
        {
            entity.ToTable("groups", table =>
                table.HasCheckConstraint("CK_groups_name_not_empty", "length(trim(\"Name\")) > 0"));
            entity.HasKey(group => group.Id);
            entity.Property(group => group.Name).HasMaxLength(100).IsRequired();
            entity.Property(group => group.CreatedAt).IsRequired();
            entity.Property(group => group.InitialBalance).HasPrecision(18, 2).IsRequired();
            entity.Property(group => group.InitialBalanceDate).IsRequired();
        });

        builder.Entity<GroupMember>(entity =>
        {
            entity.ToTable("group_members", table =>
                table.HasCheckConstraint(
                    "CK_group_members_role",
                    "\"Role\" IN ('Member', 'Administrator')"));
            entity.HasKey(member => member.Id);
            entity.Property(member => member.OpeningBalance).HasPrecision(18, 2).HasDefaultValue(0m);
            entity.Property(member => member.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.HasIndex(member => new { member.GroupId, member.UserId }).IsUnique();
            entity.HasIndex(member => member.UserId);
            entity.HasOne(member => member.Group)
                .WithMany(group => group.Members)
                .HasForeignKey(member => member.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(member => member.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<FinancialCategory>(entity =>
        {
            entity.ToTable("financial_categories", table =>
            {
                table.HasCheckConstraint("CK_financial_categories_kind", "\"Kind\" IN ('Expense', 'Income')");
                table.HasCheckConstraint("CK_financial_categories_name", "length(trim(\"Name\")) > 0");
            });
            entity.Property(category => category.Name).HasMaxLength(100).IsRequired();
            entity.Property(category => category.NormalizedName).HasMaxLength(100).IsRequired();
            entity.Property(category => category.Kind).HasConversion<string>().HasMaxLength(10);
            entity.HasIndex(category => new { category.GroupId, category.Kind, category.NormalizedName })
                .IsUnique();
            entity.HasOne<Group>().WithMany().HasForeignKey(category => category.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GroupInvitation>(entity =>
        {
            entity.ToTable("group_invitations", table =>
                table.HasCheckConstraint(
                    "CK_group_invitations_expiration",
                    "\"ExpiresAt\" > \"CreatedAt\""));
            entity.HasKey(invitation => invitation.Id);
            entity.Property(invitation => invitation.CodeHash).HasMaxLength(64).IsRequired();
            entity.Property(invitation => invitation.CreatedAt).IsRequired();
            entity.Property(invitation => invitation.ExpiresAt).IsRequired();
            entity.Property(invitation => invitation.UsedAt).IsConcurrencyToken();
            entity.HasIndex(invitation => invitation.CodeHash).IsUnique();
            entity.HasIndex(invitation => new { invitation.GroupId, invitation.ExpiresAt });
            entity.HasOne(invitation => invitation.Group)
                .WithMany(group => group.Invitations)
                .HasForeignKey(invitation => invitation.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(invitation => invitation.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Expense>(entity =>
        {
            entity.ToTable("expenses", table =>
                table.HasCheckConstraint("CK_expenses_amount_positive", "\"Amount\" > 0"));
            entity.HasKey(expense => expense.Id);
            entity.HasOne<FinancialCategory>().WithMany().HasForeignKey(expense => expense.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(expense => expense.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(expense => expense.Description).HasMaxLength(500).IsRequired();
            entity.Property(expense => expense.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(expense => expense.Category).HasMaxLength(100).IsRequired();
            entity.Property(expense => expense.Date).IsRequired();
            entity.HasIndex(expense => new { expense.RecurringExpenseId, expense.Date }).IsUnique();
            entity.HasIndex(expense => new { expense.GroupId, expense.Date });
            entity.HasIndex(expense => expense.UserId);
            entity.HasOne(expense => expense.Group)
                .WithMany(group => group.Expenses)
                .HasForeignKey(expense => expense.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(expense => expense.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<RecurringExpense>()
                .WithMany()
                .HasForeignKey(expense => expense.RecurringExpenseId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Event>(entity =>
        {
            entity.ToTable("events", table =>
                table.HasCheckConstraint(
                    "CK_events_end_after_start",
                    "\"EndsAt\" IS NULL OR \"EndsAt\" >= \"StartsAt\""));
            entity.HasKey(calendarEvent => calendarEvent.Id);
            entity.Property(calendarEvent => calendarEvent.Title).HasMaxLength(200).IsRequired();
            entity.Property(calendarEvent => calendarEvent.Description).HasMaxLength(2000);
            entity.Property(calendarEvent => calendarEvent.StartsAt).IsRequired();
            entity.HasIndex(calendarEvent => new { calendarEvent.GroupId, calendarEvent.StartsAt });
            entity.HasIndex(calendarEvent => calendarEvent.CreatedByUserId);
            entity.HasOne(calendarEvent => calendarEvent.Group)
                .WithMany(group => group.Events)
                .HasForeignKey(calendarEvent => calendarEvent.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(calendarEvent => calendarEvent.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Income>(entity =>
        {
            entity.ToTable("incomes", table =>
            {
                table.HasCheckConstraint("CK_incomes_amount_positive", "\"Amount\" > 0");
                table.HasCheckConstraint(
                    "CK_incomes_recurrence_period",
                    "\"RecurrencePeriod\" IS NULL OR \"RecurrencePeriod\" IN ('Monthly', 'Quarterly', 'Yearly')");
            });
            entity.HasKey(income => income.Id);
            entity.HasOne<FinancialCategory>().WithMany().HasForeignKey(income => income.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(income => income.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(income => income.Description).HasMaxLength(500).IsRequired();
            entity.Property(income => income.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(income => income.ExpectedDate).IsRequired();
            entity.Property(income => income.RecurrencePeriod).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(income => new { income.GroupId, income.ExpectedDate });
            entity.HasIndex(income => income.UserId);
            entity.HasOne(income => income.Group)
                .WithMany(group => group.Incomes)
                .HasForeignKey(income => income.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(income => income.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RecurringExpense>(entity =>
        {
            entity.ToTable("recurring_expenses", table =>
            {
                table.HasCheckConstraint("CK_recurring_expenses_amount_positive", "\"Amount\" > 0");
                table.HasCheckConstraint(
                    "CK_recurring_expenses_due_day",
                    "\"DueDay\" BETWEEN 1 AND 31");
                table.HasCheckConstraint(
                    "CK_recurring_expenses_recurrence_period",
                    "\"RecurrencePeriod\" IN ('Monthly', 'Quarterly', 'Yearly')");
            });
            entity.HasKey(expense => expense.Id);
            entity.HasOne<FinancialCategory>().WithMany().HasForeignKey(expense => expense.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(expense => expense.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(expense => expense.Description).HasMaxLength(500).IsRequired();
            entity.Property(expense => expense.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(expense => expense.Category).HasMaxLength(100).IsRequired();
            entity.Property(expense => expense.DueDay).IsRequired();
            entity.Property(expense => expense.StartDate).IsRequired();
            entity.Property(expense => expense.RecurrencePeriod)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(expense => expense.IsActive).IsRequired();
            entity.HasIndex(expense => new { expense.GroupId, expense.IsActive });
            entity.HasOne(expense => expense.Group)
                .WithMany(group => group.RecurringExpenses)
                .HasForeignKey(expense => expense.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IncomeRealization>(entity =>
        {
            entity.ToTable("income_realizations", table =>
                table.HasCheckConstraint(
                    "CK_income_realizations_amount_positive",
                    "\"Amount\" > 0"));
            entity.HasKey(realization => realization.Id);
            entity.Property(realization => realization.Description).HasMaxLength(500).IsRequired();
            entity.HasOne<FinancialCategory>().WithMany().HasForeignKey(realization => realization.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(realization => realization.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(realization => realization.OccurrenceDate).IsRequired();
            entity.Property(realization => realization.ReceivedDate).IsRequired();
            entity.Property(realization => realization.Amount).HasPrecision(18, 2).IsRequired();
            entity.HasIndex(realization => new
            {
                realization.IncomeId,
                realization.OccurrenceDate
            }).IsUnique();
            entity.HasIndex(realization => realization.ReceivedDate);
            entity.HasOne(realization => realization.Income)
                .WithMany()
                .HasForeignKey(realization => realization.IncomeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
