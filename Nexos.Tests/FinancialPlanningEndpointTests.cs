using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexos.Application.Authentication;
using Nexos.Application.Categories;
using Nexos.Application.Expenses;
using Nexos.Application.FinancialPlanning;
using Nexos.Application.Groups;
using Nexos.Domain.Enums;

namespace Nexos.Tests;

public sealed class FinancialPlanningEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task IncomeAndRecurringExpenseEndpoints_SupportCrud()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        DateOnly today = Today;

        HttpResponseMessage createIncomeResponse = await SendAsync(
            HttpMethod.Post,
            "/api/incomes",
            user.Token,
            new CreateIncomeRequest
            {
                Description = "Salario",
                Amount = 5000m,
                ExpectedDate = today.AddMonths(1),
                RecurrencePeriod = RecurrencePeriod.Monthly,
                GroupId = group.Id
            });
        Assert.True(
            createIncomeResponse.StatusCode == HttpStatusCode.Created,
            await createIncomeResponse.Content.ReadAsStringAsync());
        IncomeResponse? income =
            await createIncomeResponse.Content.ReadFromJsonAsync<IncomeResponse>(JsonOptions);
        Assert.NotNull(income);
        Assert.Equal(user.Id, income.CreatedByUserId);
        Assert.Equal(RecurrencePeriod.Monthly, income.RecurrencePeriod);

        HttpResponseMessage incomesResponse =
            await SendAsync(HttpMethod.Get, "/api/incomes", user.Token);
        IncomeResponse[]? incomes =
            await incomesResponse.Content.ReadFromJsonAsync<IncomeResponse[]>(JsonOptions);
        Assert.Equal(HttpStatusCode.OK, incomesResponse.StatusCode);
        Assert.NotNull(incomes);
        Assert.Contains(incomes, item => item.Id == income.Id);

        HttpResponseMessage updateIncomeResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/incomes/{income.Id}",
            user.Token,
            new UpdateIncomeRequest
            {
                Description = "Salario atualizado",
                Amount = 5200m,
                ExpectedDate = today.AddMonths(1),
                RecurrencePeriod = RecurrencePeriod.Quarterly
            });
        Assert.Equal(HttpStatusCode.OK, updateIncomeResponse.StatusCode);
        IncomeResponse? updatedIncome =
            await updateIncomeResponse.Content.ReadFromJsonAsync<IncomeResponse>(JsonOptions);
        Assert.Equal(5200m, updatedIncome?.Amount);
        Assert.Equal(RecurrencePeriod.Quarterly, updatedIncome?.RecurrencePeriod);

        HttpResponseMessage deleteIncomeResponse =
            await SendAsync(HttpMethod.Delete, $"/api/incomes/{income.Id}", user.Token);
        Assert.Equal(HttpStatusCode.NoContent, deleteIncomeResponse.StatusCode);

        HttpResponseMessage createRecurringResponse = await SendAsync(
            HttpMethod.Post,
            "/api/recurring-expenses",
            user.Token,
            new CreateRecurringExpenseRequest
            {
                Description = "Aluguel",
                Amount = 1500m,
                Category = "Moradia",
                DueDay = 10,
                StartDate = today,
                RecurrencePeriod = RecurrencePeriod.Monthly,
                GroupId = group.Id
            });
        Assert.True(
            createRecurringResponse.StatusCode == HttpStatusCode.Created,
            await createRecurringResponse.Content.ReadAsStringAsync());
        RecurringExpenseResponse? recurringExpense =
            await createRecurringResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse>(
                JsonOptions);
        Assert.NotNull(recurringExpense);
        Assert.True(recurringExpense.IsActive);

        HttpResponseMessage recurringListResponse =
            await SendAsync(HttpMethod.Get, "/api/recurring-expenses", user.Token);
        RecurringExpenseResponse[]? recurringExpenses =
            await recurringListResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse[]>(
                JsonOptions);
        Assert.Equal(HttpStatusCode.OK, recurringListResponse.StatusCode);
        Assert.NotNull(recurringExpenses);
        Assert.Contains(recurringExpenses, item => item.Id == recurringExpense.Id);

        HttpResponseMessage updateRecurringResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/recurring-expenses/{recurringExpense.Id}",
            user.Token,
            new UpdateRecurringExpenseRequest
            {
                Description = "Aluguel atualizado",
                Amount = 1600m,
                Category = "Moradia",
                DueDay = 12,
                StartDate = today,
                RecurrencePeriod = RecurrencePeriod.Quarterly,
                IsActive = false
            });
        Assert.Equal(HttpStatusCode.OK, updateRecurringResponse.StatusCode);
        RecurringExpenseResponse? updatedRecurring =
            await updateRecurringResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse>(
                JsonOptions);
        Assert.Equal(1600m, updatedRecurring?.Amount);
        Assert.False(updatedRecurring?.IsActive);

        HttpResponseMessage deleteRecurringResponse = await SendAsync(
            HttpMethod.Delete,
            $"/api/recurring-expenses/{recurringExpense.Id}",
            user.Token);
        Assert.Equal(HttpStatusCode.NoContent, deleteRecurringResponse.StatusCode);
    }

    [Fact]
    public async Task Projection_SeparatesRealizedAndForecastAmountsAndDeduplicatesExpenses()
    {
        TestUser member = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(member);
        TestUser outsider = await RegisterAndLoginAsync();
        DateOnly today = Today;
        DateOnly referenceDate = today.AddDays(-1);

        HttpResponseMessage settingsResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/groups/{group.Id}/financial-settings",
            member.Token,
            new UpdateFinancialSettingsRequest
            {
                InitialBalance = 500m,
                InitialBalanceDate = referenceDate
            });
        Assert.Equal(HttpStatusCode.OK, settingsResponse.StatusCode);
        FinancialSettingsResponse? settings =
            await settingsResponse.Content.ReadFromJsonAsync<FinancialSettingsResponse>();
        Assert.Equal(referenceDate, settings?.InitialBalanceDate);

        HttpResponseMessage incomeCreateResponse = await SendAsync(
            HttpMethod.Post,
            "/api/incomes",
            member.Token,
            new CreateIncomeRequest
            {
                Description = "Receita recebida",
                Amount = 100m,
                ExpectedDate = today,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, incomeCreateResponse.StatusCode);
        IncomeResponse? income =
            await incomeCreateResponse.Content.ReadFromJsonAsync<IncomeResponse>();
        Assert.NotNull(income);

        CreateIncomeRealizationRequest realizationRequest = new()
        {
            OccurrenceDate = today,
            ReceivedDate = today,
            Amount = 100m
        };
        HttpResponseMessage realizationResponse = await SendAsync(
            HttpMethod.Post,
            $"/api/incomes/{income.Id}/realizations",
            member.Token,
            realizationRequest);
        Assert.Equal(HttpStatusCode.Created, realizationResponse.StatusCode);

        HttpResponseMessage duplicateRealizationResponse = await SendAsync(
            HttpMethod.Post,
            $"/api/incomes/{income.Id}/realizations",
            member.Token,
            realizationRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateRealizationResponse.StatusCode);

        HttpResponseMessage realizationsListResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/incomes/{income.Id}/realizations",
            member.Token);
        IncomeRealizationResponse[]? realizations =
            await realizationsListResponse.Content.ReadFromJsonAsync<IncomeRealizationResponse[]>();
        Assert.Equal(HttpStatusCode.OK, realizationsListResponse.StatusCode);
        Assert.Single(realizations!);

        HttpResponseMessage deleteRealizedIncomeResponse =
            await SendAsync(HttpMethod.Delete, $"/api/incomes/{income.Id}", member.Token);
        Assert.Equal(HttpStatusCode.Conflict, deleteRealizedIncomeResponse.StatusCode);

        HttpResponseMessage recurringCreateResponse = await SendAsync(
            HttpMethod.Post,
            "/api/recurring-expenses",
            member.Token,
            new CreateRecurringExpenseRequest
            {
                Description = "Internet",
                Amount = 25m,
                Category = "Servicos",
                DueDay = today.Day,
                StartDate = today,
                RecurrencePeriod = RecurrencePeriod.Monthly,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, recurringCreateResponse.StatusCode);
        RecurringExpenseResponse? recurringExpense =
            await recurringCreateResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse>(
                JsonOptions);
        Assert.NotNull(recurringExpense);

        HttpResponseMessage linkedExpenseResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            member.Token,
            new CreateExpenseRequest
            {
                Description = "Internet",
                Amount = 25m,
                Category = "Servicos",
                Date = today,
                ResponsibleUserId = member.Id,
                GroupId = group.Id,
                RecurringExpenseId = recurringExpense.Id
            });
        Assert.Equal(HttpStatusCode.Created, linkedExpenseResponse.StatusCode);

        HttpResponseMessage paidExpenseResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            member.Token,
            new CreateExpenseRequest
            {
                Description = "Compra paga",
                Amount = 10m,
                Category = "Mercado",
                Date = today,
                PaidDate = today,
                ResponsibleUserId = member.Id,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, paidExpenseResponse.StatusCode);

        HttpResponseMessage projectionResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/financial-projection/{group.Id}?months=3",
            member.Token);
        Assert.Equal(HttpStatusCode.OK, projectionResponse.StatusCode);
        FinancialProjectionResponse? projection =
            await projectionResponse.Content.ReadFromJsonAsync<FinancialProjectionResponse>();
        Assert.NotNull(projection);
        Assert.True(projection.IsEstimate);
        Assert.Contains("estimativa", projection.Disclaimer, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, projection.Periods.Count);
        Assert.Equal(500m, projection.Periods[0].StartingBalance);
        Assert.Equal(100m, projection.Periods[0].RealizedIncome);
        Assert.Equal(0m, projection.Periods[0].ForecastIncome);
        Assert.Equal(10m, projection.Periods[0].RealizedExpenses);
        Assert.Equal(25m, projection.Periods[0].ForecastExpenses);
        Assert.Equal(565m, projection.Periods[0].ProjectedBalance);
        Assert.Equal(25m, projection.Periods[1].ForecastExpenses);

        HttpResponseMessage invalidPeriodResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/financial-projection/{group.Id}?months=4",
            member.Token);
        HttpResponseMessage unauthorizedProjectionResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/financial-projection/{group.Id}?months=3",
            outsider.Token);
        HttpResponseMessage unauthorizedSettingsResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/groups/{group.Id}/financial-settings",
            outsider.Token,
            new UpdateFinancialSettingsRequest
            {
                InitialBalance = 1m,
                InitialBalanceDate = today
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPeriodResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unauthorizedProjectionResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unauthorizedSettingsResponse.StatusCode);
    }

    [Fact]
    public async Task FinancialRecords_AreRestrictedToGroupMembers()
    {
        TestUser member = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(member);
        TestUser outsider = await RegisterAndLoginAsync();

        HttpResponseMessage createIncomeResponse = await SendAsync(
            HttpMethod.Post,
            "/api/incomes",
            outsider.Token,
            new CreateIncomeRequest
            {
                Description = "Receita",
                Amount = 50m,
                ExpectedDate = Today,
                GroupId = group.Id
            });
        HttpResponseMessage createRecurringResponse = await SendAsync(
            HttpMethod.Post,
            "/api/recurring-expenses",
            outsider.Token,
            new CreateRecurringExpenseRequest
            {
                Description = "Conta",
                Amount = 20m,
                Category = "Casa",
                DueDay = 1,
                StartDate = Today,
                RecurrencePeriod = RecurrencePeriod.Monthly,
                GroupId = group.Id
            });

        Assert.Equal(HttpStatusCode.NotFound, createIncomeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, createRecurringResponse.StatusCode);
    }

    [Fact]
    public async Task FinancialInputs_RejectFutureActualDatesAndInvalidOccurrences()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        DateOnly today = Today;

        HttpResponseMessage futureBalanceDateResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/groups/{group.Id}/financial-settings",
            user.Token,
            new UpdateFinancialSettingsRequest
            {
                InitialBalance = 100m,
                InitialBalanceDate = today.AddDays(1)
            });
        Assert.Equal(HttpStatusCode.BadRequest, futureBalanceDateResponse.StatusCode);

        HttpResponseMessage invalidDueDayResponse = await SendAsync(
            HttpMethod.Post,
            "/api/recurring-expenses",
            user.Token,
            new CreateRecurringExpenseRequest
            {
                Description = "Dia inválido",
                Amount = 50m,
                Category = "Casa",
                DueDay = 32,
                StartDate = today,
                RecurrencePeriod = RecurrencePeriod.Monthly,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidDueDayResponse.StatusCode);

        HttpResponseMessage recurringIncomeResponse = await SendAsync(
            HttpMethod.Post,
            "/api/incomes",
            user.Token,
            new CreateIncomeRequest
            {
                Description = "Receita trimestral",
                Amount = 300m,
                ExpectedDate = today,
                RecurrencePeriod = RecurrencePeriod.Quarterly,
                GroupId = group.Id
            });
        IncomeResponse? income =
            await recurringIncomeResponse.Content.ReadFromJsonAsync<IncomeResponse>(JsonOptions);
        Assert.Equal(HttpStatusCode.Created, recurringIncomeResponse.StatusCode);
        Assert.NotNull(income);

        HttpResponseMessage invalidOccurrenceResponse = await SendAsync(
            HttpMethod.Post,
            $"/api/incomes/{income.Id}/realizations",
            user.Token,
            new CreateIncomeRealizationRequest
            {
                OccurrenceDate = today.AddMonths(1),
                ReceivedDate = today,
                Amount = 300m
            });
        Assert.Equal(HttpStatusCode.BadRequest, invalidOccurrenceResponse.StatusCode);

        HttpResponseMessage futurePaidDateResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            user.Token,
            new CreateExpenseRequest
            {
                Description = "Pagamento futuro",
                Amount = 25m,
                Category = "Casa",
                Date = today.AddDays(1),
                PaidDate = today.AddDays(1),
                ResponsibleUserId = user.Id,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.BadRequest, futurePaidDateResponse.StatusCode);
    }

    [Fact]
    public async Task GroupMemberCanManageOnlyUnusedCustomCategoriesOfTheirGroup()
    {
        TestUser admin = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(admin);
        TestUser member = await JoinAsMemberAsync(admin, group.Id);
        TestUser outsider = await RegisterAndLoginAsync();
        string path = $"/api/groups/{group.Id}/categories";
        var presets = await ReadAsync<FinancialCategoryResponse[]>(HttpMethod.Get, path, member);
        Assert.Equal(12, presets.Count(c => c.Kind == FinancialCategoryKind.Expense && c.IsPredefined));
        Assert.Equal(7, presets.Count(c => c.Kind == FinancialCategoryKind.Income && c.IsPredefined));
        var preset = Assert.Single(presets, c => c.Name == "Salário");
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(HttpMethod.Put, $"{path}/{preset.Id}", member.Token, new { name = "Outro nome" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, $"{path}/{preset.Id}", member.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, path, outsider.Token)).StatusCode);

        var custom = await ReadAsync<FinancialCategoryResponse>(HttpMethod.Post, path, member,
            new { name = "  Feira   local ", kind = "Expense" });
        Assert.Equal("Feira local", custom.Name);
        Assert.Equal(HttpStatusCode.Conflict,
            (await SendAsync(HttpMethod.Post, path, member.Token, new { name = "FEIRA LOCAL", kind = "Expense" })).StatusCode);
        var otherKind = await ReadAsync<FinancialCategoryResponse>(HttpMethod.Post, path, member,
            new { name = "FEIRA LOCAL", kind = "Income" });
        Assert.NotEqual(custom.Id, otherKind.Id);

        var expense = await ReadAsync<ExpenseResponse>(HttpMethod.Post, "/api/expenses", admin,
            new { description = "Feira", amount = 5, date = Today, categoryId = custom.Id, ownerUserId = member.Id, groupId = group.Id });
        Assert.Equal(member.Id, expense.OwnerUserId);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/api/expenses", admin.Token,
            new { description = "Erro", amount = 5, date = Today, categoryId = otherKind.Id, groupId = group.Id })).StatusCode);
        GroupResponse another = await CreateGroupAsync(admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/api/expenses", admin.Token,
            new { description = "Erro", amount = 5, date = Today, categoryId = custom.Id, groupId = another.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, "/api/expenses", admin.Token,
            new { description = "Erro", amount = 5, date = Today, categoryId = custom.Id, ownerUserId = outsider.Id, groupId = group.Id })).StatusCode);

        await ReadAsync<FinancialCategoryResponse>(HttpMethod.Put, $"{path}/{custom.Id}", member, new { name = "Feira semanal" });
        Assert.Equal("Feira semanal", (await ReadAsync<ExpenseResponse>(HttpMethod.Get, $"/api/expenses/{expense.Id}", admin)).Category);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, $"{path}/{custom.Id}", member.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"/api/expenses/{expense.Id}", admin.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"{path}/{custom.Id}", member.Token)).StatusCode);
    }

    [Fact]
    public async Task ReceiptKeepsItsClassificationAndDescriptionWhenForecastChanges()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        string categories = $"/api/groups/{group.Id}/categories";
        var old = await ReadAsync<FinancialCategoryResponse>(HttpMethod.Post, categories, user, new { name = "Contrato", kind = "Income" });
        var next = (await ReadAsync<FinancialCategoryResponse[]>(HttpMethod.Get, categories, user)).Single(c => c.Name == "Vendas");
        var income = await ReadAsync<IncomeResponse>(HttpMethod.Post, "/api/incomes", user, new {
            description = "Original", amount = 35, expectedDate = Today, recurrencePeriod = "Monthly",
            categoryId = old.Id, ownerUserId = user.Id, groupId = group.Id
        });
        string path = $"/api/incomes/{income.Id}";
        await ReadAsync<IncomeRealizationResponse>(HttpMethod.Post, $"{path}/realizations", user,
            new { occurrenceDate = Today, receivedDate = Today, amount = 30 });
        var forecast = await ReadAsync<IncomeResponse>(HttpMethod.Put, path, user, new {
            description = "Alterada", amount = 40, expectedDate = Today, recurrencePeriod = "Monthly",
            categoryId = next.Id, ownerUserId = (Guid?)null
        });
        Assert.Null(forecast.OwnerUserId);
        Assert.Equal(user.Id, forecast.CreatedByUserId);
        var receipt = Assert.Single(await ReadAsync<IncomeRealizationResponse[]>(HttpMethod.Get, $"{path}/realizations", user));
        Assert.Equal(("Original", old.Id, user.Id, 30m), (receipt.Description, receipt.CategoryId, receipt.OwnerUserId, receipt.Amount));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, $"{categories}/{old.Id}", user.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, path, user.Token, new {
            description = "Alterada", amount = 40, expectedDate = Today.AddDays(1), recurrencePeriod = "Monthly"
        })).StatusCode);
    }

    [Fact]
    public async Task ExpenseEditDistinguishesOmittedFieldsFromExplicitNull()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        var recurring = await ReadAsync<RecurringExpenseResponse>(HttpMethod.Post, "/api/recurring-expenses", user,
            new { description = "Conta", amount = 10, category = "Casa", dueDay = Today.Day, startDate = Today,
                recurrencePeriod = "Monthly", groupId = group.Id });
        var expense = await ReadAsync<ExpenseResponse>(HttpMethod.Post, "/api/expenses", user,
            new { description = "Conta", amount = 10, date = Today, paidDate = Today, recurringExpenseId = recurring.Id,
                category = "Casa", responsibleUserId = user.Id, groupId = group.Id });
        var same = await ReadAsync<ExpenseResponse>(HttpMethod.Put, $"/api/expenses/{expense.Id}", user,
            new { description = "Conta", amount = 15, categoryId = expense.CategoryId, date = Today });
        Assert.Equal((Today, recurring.Id, user.Id), (same.PaidDate, same.RecurringExpenseId, same.OwnerUserId));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Put, $"/api/recurring-expenses/{recurring.Id}", user.Token,
            new { description = "Conta", amount = 10, categoryId = recurring.CategoryId, dueDay = Today.Day,
                startDate = Today.AddMonths(1), recurrencePeriod = "Monthly", isActive = true })).StatusCode);

        var cleared = await ReadAsync<ExpenseResponse>(HttpMethod.Put, $"/api/expenses/{expense.Id}", user,
            new { description = "Conta", amount = 15, date = Today, paidDate = (DateOnly?)null,
                ownerUserId = (Guid?)null, recurringExpenseId = (Guid?)null });
        Assert.Null(cleared.PaidDate);
        Assert.Null(cleared.RecurringExpenseId);
        Assert.Null(cleared.OwnerUserId);
    }

    [Fact]
    public async Task AllocationRequiresExactMembershipAndReconciliationWithoutPartialWrites()
    {
        TestUser admin = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(admin);
        TestUser member = await JoinAsMemberAsync(admin, group.Id);
        string path = $"/api/groups/{group.Id}";
        object Allocation(object balances, decimal shared) =>
            new { initialBalance = 40m, initialBalanceDate = Today, memberBalances = balances, sharedOpeningBalance = shared };
        object Amount(Guid user, decimal amount) => new { userId = user, amount };

        var allocations = new[] { Amount(admin.Id, 70m), Amount(member.Id, -10m) };
        var settings = await ReadAsync<FinancialSettingsResponse>(HttpMethod.Put, $"{path}/financial-settings", member,
            Allocation(allocations, -20m));
        Assert.Equal(-20m, settings.SharedOpeningBalance);
        foreach (object invalid in new object[] {
            Allocation(allocations, 0), Allocation(new[] { Amount(admin.Id, 70), Amount(admin.Id, -10) }, -20),
            Allocation(new[] { Amount(admin.Id, 40) }, 0), Allocation(new[] { Amount(admin.Id, 20), Amount(Guid.NewGuid(), 20) }, 0),
            Allocation(new[] { Amount(admin.Id, 70.001m), Amount(member.Id, -10.001m) }, -20)
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Put, $"{path}/financial-settings", member.Token, invalid)).StatusCode);

        var members = await ReadAsync<GroupMemberResponse[]>(HttpMethod.Get, $"{path}/members", admin);
        Assert.Equal(70m, members.Single(m => m.UserId == admin.Id).OpeningBalance);
        Assert.Equal(-10m, members.Single(m => m.UserId == member.Id).OpeningBalance);
        await ReadAsync<FinancialSettingsResponse>(HttpMethod.Put, $"{path}/financial-settings", member,
            new { initialBalance = 90, initialBalanceDate = Today.AddDays(-1) });
        var saved = await ReadAsync<GroupResponse>(HttpMethod.Get, path, admin);
        Assert.Equal((90m, 30m, Today.AddDays(-1)), (saved.InitialBalance, saved.SharedOpeningBalance, saved.InitialBalanceDate));
    }

    private async Task<TestUser> JoinAsMemberAsync(TestUser admin, Guid groupId)
    {
        var invitation = await ReadAsync<GroupInvitationResponse>(HttpMethod.Post, $"/api/groups/{groupId}/invite", admin);
        var member = await RegisterAndLoginAsync();
        await ReadAsync<GroupResponse>(HttpMethod.Post, "/api/groups/join", member, new { invitation.Code });
        return member;
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, TestUser user, object? body = null)
    {
        using var response = await SendAsync(method, path, user.Token, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    [Fact]
    public async Task CashReport_UsesStoredClassificationAndRefreshesAfterEditsAndDeletion()
    {
        var member = await RegisterAndLoginAsync();
        var outsider = await RegisterAndLoginAsync();
        var group = await CreateGroupAsync(member);
        string path = $"/api/groups/{group.Id}/financial-report";
        var query = new FinancialReportRequest { From = Today, To = Today, Scope = MemberScope.Shared };
        async Task<FinancialReport> ReportAsync(FinancialReportRequest filter)
        {
            var response = await SendAsync(HttpMethod.Post, path, member.Token, filter);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<FinancialReport>(JsonOptions))!;
        }
        var initial = await ReportAsync(query);
        var category = initial.Categories.Single(c => c.Kind == FinancialCategoryKind.Expense && c.Name == "Alimentação");
        var create = await SendAsync(HttpMethod.Post, "/api/expenses", member.Token,
            new { groupId = group.Id, description = "Feira", categoryId = category.Id, ownerUserId = (Guid?)null,
                date = Today, paidDate = Today, amount = 50m });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var expense = (await create.Content.ReadFromJsonAsync<ExpenseResponse>(JsonOptions))!;
        Assert.Equal(50m, (await ReportAsync(query)).Cash!.Expense);
        var update = await SendAsync(HttpMethod.Put, $"/api/expenses/{expense.Id}", member.Token,
            new { description = "Feira", categoryId = category.Id, ownerUserId = member.Id,
                date = Today, paidDate = Today, amount = 75m });
        Assert.True(update.IsSuccessStatusCode, await update.Content.ReadAsStringAsync());
        Assert.Empty((await ReportAsync(query)).Cash!.Movements);
        var mine = query with { Scope = MemberScope.Selected, MemberIds = [member.Id], CategoryId = category.Id };
        Assert.Equal(75m, (await ReportAsync(mine)).Cash!.Expense);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Post, path, member.Token,
            mine with { MemberIds = [outsider.Id] })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Post, path, outsider.Token, query)).StatusCode);
        var deletion = await SendAsync(HttpMethod.Delete, $"/api/expenses/{expense.Id}", member.Token);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);
        Assert.Equal(0m, (await ReportAsync(mine)).Cash!.Expense);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private async Task<TestUser> RegisterAndLoginAsync()
    {
        string email = $"user-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage registerResponse = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Financial User",
                Email = email,
                Password = "Nexos!Pass123"
            });
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        UserResponse? registeredUser =
            await registerResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(registeredUser);

        HttpResponseMessage loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = email, Password = "Nexos!Pass123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        LoginResponse? login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        return new TestUser(registeredUser.Id, login.AccessToken);
    }

    private async Task<GroupResponse> CreateGroupAsync(TestUser user)
    {
        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            "/api/groups",
            user.Token,
            new CreateGroupRequest { Name = "Financas", InitialBalance = 0 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        GroupResponse? group =
            await response.Content.ReadFromJsonAsync<GroupResponse>(JsonOptions);
        Assert.NotNull(group);
        return group;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string token,
        object? body = null)
    {
        using HttpRequestMessage request = new(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        return await _client.SendAsync(request);
    }

    private sealed record TestUser(Guid Id, string Token);
}
