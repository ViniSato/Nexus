using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFinancialPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "StartDate",
                table: "recurring_expenses",
                type: "date",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE recurring_expenses SET \"StartDate\" = " +
                "(CURRENT_TIMESTAMP AT TIME ZONE 'UTC')::date;");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "StartDate",
                table: "recurring_expenses",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "InitialBalanceDate",
                table: "groups",
                type: "date",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE groups SET \"InitialBalanceDate\" = " +
                "(CURRENT_TIMESTAMP AT TIME ZONE 'UTC')::date;");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "InitialBalanceDate",
                table: "groups",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PaidDate",
                table: "expenses",
                type: "date",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE expenses
                SET "PaidDate" = "Date"
                WHERE "Date" <= (CURRENT_TIMESTAMP AT TIME ZONE 'UTC')::date;
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "RecurringExpenseId",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "income_realizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IncomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReceivedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_income_realizations", x => x.Id);
                    table.CheckConstraint("CK_income_realizations_amount_positive", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_income_realizations_incomes_IncomeId",
                        column: x => x.IncomeId,
                        principalTable: "incomes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_expenses_RecurringExpenseId_Date",
                table: "expenses",
                columns: new[] { "RecurringExpenseId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_income_realizations_IncomeId_OccurrenceDate",
                table: "income_realizations",
                columns: new[] { "IncomeId", "OccurrenceDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_income_realizations_ReceivedDate",
                table: "income_realizations",
                column: "ReceivedDate");

            migrationBuilder.AddForeignKey(
                name: "FK_expenses_recurring_expenses_RecurringExpenseId",
                table: "expenses",
                column: "RecurringExpenseId",
                principalTable: "recurring_expenses",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_expenses_recurring_expenses_RecurringExpenseId",
                table: "expenses");

            migrationBuilder.DropTable(
                name: "income_realizations");

            migrationBuilder.DropIndex(
                name: "IX_expenses_RecurringExpenseId_Date",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "recurring_expenses");

            migrationBuilder.DropColumn(
                name: "InitialBalanceDate",
                table: "groups");

            migrationBuilder.DropColumn(
                name: "PaidDate",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "RecurringExpenseId",
                table: "expenses");
        }
    }
}
