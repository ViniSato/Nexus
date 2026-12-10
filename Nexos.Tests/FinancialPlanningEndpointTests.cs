using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexos.Application.Authentication;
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
