using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FinancialClassification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "recurring_expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "recurring_expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "incomes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "incomes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "income_realizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "income_realizations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "income_realizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpeningBalance",
                table: "group_members",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "financial_categories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    IsPredefined = table.Column<bool>(type: "boolean", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_categories", x => x.Id);
                    table.CheckConstraint("CK_financial_categories_kind", "\"Kind\" IN ('Expense', 'Income')");
                    table.CheckConstraint("CK_financial_categories_name", "length(trim(\"Name\")) > 0");
                    table.ForeignKey(
                        name: "FK_financial_categories_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expenses_CategoryId",
                table: "recurring_expenses",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_expenses_OwnerUserId",
                table: "recurring_expenses",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_incomes_CategoryId",
                table: "incomes",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_incomes_OwnerUserId",
                table: "incomes",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_income_realizations_CategoryId",
                table: "income_realizations",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_income_realizations_OwnerUserId",
                table: "income_realizations",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_expenses_CategoryId",
                table: "expenses",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_expenses_OwnerUserId",
                table: "expenses",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_financial_categories_GroupId_Kind_NormalizedName",
                table: "financial_categories",
                columns: new[] { "GroupId", "Kind", "NormalizedName" },
                unique: true);

            // PostgreSQL's C locale does not uppercase Portuguese accents. Normalize those
            // explicitly as well so imported keys match the application's invariant casing.
            static string Key(string name) =>
                $"upper(translate({name}, 'áàâãäéèêëíìîïóòôõöúùûüçñ', 'ÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ'))";
            const string clean = """coalesce(nullif(btrim(regexp_replace(normalize("Category", NFC), '[[:space:]]+', ' ', 'g')), ''), 'Outros')""";

            migrationBuilder.Sql($"""
                INSERT INTO financial_categories ("Id", "GroupId", "Kind", "Name", "NormalizedName", "IsPredefined")
                SELECT gen_random_uuid(), g."Id", p.kind, p.name, {Key("p.name")}, true
                FROM groups g CROSS JOIN (VALUES
                    ('Expense','Alimentação'), ('Expense','Moradia'), ('Expense','Transporte'),
                    ('Expense','Saúde'), ('Expense','Educação'), ('Expense','Lazer'), ('Expense','Compras'),
                    ('Expense','Assinaturas e serviços'), ('Expense','Contas e utilidades'),
                    ('Expense','Impostos e taxas'), ('Expense','Viagens'), ('Expense','Outros'),
                    ('Income','Salário'), ('Income','Freelance'), ('Income','Investimentos'),
                    ('Income','Rendimentos'), ('Income','Reembolsos'), ('Income','Vendas'), ('Income','Outros')
                ) AS p(kind, name);

                WITH legacy AS (
                    SELECT "GroupId", {clean} AS name FROM expenses
                    UNION ALL
                    SELECT "GroupId", {clean} AS name FROM recurring_expenses
                )
                INSERT INTO financial_categories ("Id", "GroupId", "Kind", "Name", "NormalizedName", "IsPredefined")
                SELECT gen_random_uuid(), "GroupId", 'Expense', min(name), {Key("name")}, false
                FROM legacy GROUP BY "GroupId", {Key("name")}
                ON CONFLICT ("GroupId", "Kind", "NormalizedName") DO NOTHING;

                UPDATE expenses e SET "CategoryId" = c."Id", "OwnerUserId" = e."UserId"
                FROM financial_categories c WHERE e."GroupId" = c."GroupId" AND c."Kind" = 'Expense'
                    AND c."NormalizedName" = {Key(clean)};
                UPDATE recurring_expenses e SET "CategoryId" = c."Id"
                FROM financial_categories c WHERE e."GroupId" = c."GroupId" AND c."Kind" = 'Expense'
                    AND c."NormalizedName" = {Key(clean)};

                UPDATE incomes i SET "CategoryId" = c."Id" FROM financial_categories c
                WHERE i."GroupId" = c."GroupId" AND c."Kind" = 'Income' AND c."Name" = 'Outros';
                UPDATE income_realizations r
                SET "CategoryId" = i."CategoryId", "OwnerUserId" = i."OwnerUserId", "Description" = i."Description"
                FROM incomes i WHERE r."IncomeId" = i."Id";
                """);

            foreach (string table in new[] { "expenses", "recurring_expenses", "incomes", "income_realizations" })
            {
                migrationBuilder.AlterColumn<Guid>(
                    name: "CategoryId", table: table, type: "uuid", nullable: false,
                    oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
            }
            migrationBuilder.AlterColumn<string>(
                name: "Description", table: "income_realizations", type: "character varying(500)",
                maxLength: 500, nullable: false, oldClrType: typeof(string),
                oldType: "character varying(500)", oldMaxLength: 500, oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_expenses_AspNetUsers_OwnerUserId",
                table: "expenses",
                column: "OwnerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_expenses_financial_categories_CategoryId",
                table: "expenses",
                column: "CategoryId",
                principalTable: "financial_categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_income_realizations_AspNetUsers_OwnerUserId",
                table: "income_realizations",
                column: "OwnerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_income_realizations_financial_categories_CategoryId",
                table: "income_realizations",
                column: "CategoryId",
                principalTable: "financial_categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_incomes_AspNetUsers_OwnerUserId",
                table: "incomes",
                column: "OwnerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_incomes_financial_categories_CategoryId",
                table: "incomes",
                column: "CategoryId",
                principalTable: "financial_categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_recurring_expenses_AspNetUsers_OwnerUserId",
                table: "recurring_expenses",
                column: "OwnerUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_recurring_expenses_financial_categories_CategoryId",
                table: "recurring_expenses",
                column: "CategoryId",
                principalTable: "financial_categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_expenses_AspNetUsers_OwnerUserId",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_expenses_financial_categories_CategoryId",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_income_realizations_AspNetUsers_OwnerUserId",
                table: "income_realizations");

            migrationBuilder.DropForeignKey(
                name: "FK_income_realizations_financial_categories_CategoryId",
                table: "income_realizations");

            migrationBuilder.DropForeignKey(
                name: "FK_incomes_AspNetUsers_OwnerUserId",
                table: "incomes");

            migrationBuilder.DropForeignKey(
                name: "FK_incomes_financial_categories_CategoryId",
                table: "incomes");

            migrationBuilder.DropForeignKey(
                name: "FK_recurring_expenses_AspNetUsers_OwnerUserId",
                table: "recurring_expenses");

            migrationBuilder.DropForeignKey(
                name: "FK_recurring_expenses_financial_categories_CategoryId",
                table: "recurring_expenses");

            migrationBuilder.DropTable(
                name: "financial_categories");

            migrationBuilder.DropIndex(
                name: "IX_recurring_expenses_CategoryId",
                table: "recurring_expenses");

            migrationBuilder.DropIndex(
                name: "IX_recurring_expenses_OwnerUserId",
                table: "recurring_expenses");

            migrationBuilder.DropIndex(
                name: "IX_incomes_CategoryId",
                table: "incomes");

            migrationBuilder.DropIndex(
                name: "IX_incomes_OwnerUserId",
                table: "incomes");

            migrationBuilder.DropIndex(
                name: "IX_income_realizations_CategoryId",
                table: "income_realizations");

            migrationBuilder.DropIndex(
                name: "IX_income_realizations_OwnerUserId",
                table: "income_realizations");

            migrationBuilder.DropIndex(
                name: "IX_expenses_CategoryId",
                table: "expenses");

            migrationBuilder.DropIndex(
                name: "IX_expenses_OwnerUserId",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "recurring_expenses");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "recurring_expenses");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "incomes");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "incomes");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "income_realizations");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "income_realizations");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "income_realizations");

            migrationBuilder.DropColumn(
                name: "OpeningBalance",
                table: "group_members");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "expenses");
        }
    }
}
