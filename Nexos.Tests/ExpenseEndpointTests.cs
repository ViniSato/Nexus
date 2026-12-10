using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexos.Application.Authentication;
using Nexos.Application.Expenses;
using Nexos.Application.Groups;
using Nexos.Domain.Enums;

namespace Nexos.Tests;

public sealed class ExpenseEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ExpenseCrud_ReturnsDtosAndPersistsUpdates()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);

        HttpResponseMessage createResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            user.Token,
            new CreateExpenseRequest
            {
                Description = "Compras",
                Amount = 75.40m,
                Category = "Mercado",
                Date = new DateOnly(2026, 12, 1),
                ResponsibleUserId = user.Id,
                GroupId = group.Id
            });

        Assert.True(
            createResponse.StatusCode == HttpStatusCode.Created,
            await createResponse.Content.ReadAsStringAsync());
        Assert.NotNull(createResponse.Headers.Location);
        ExpenseResponse? created =
            await createResponse.Content.ReadFromJsonAsync<ExpenseResponse>();
        Assert.NotNull(created);
        Assert.Equal(user.Id, created.ResponsibleUserId);
        Assert.Equal(group.Id, created.GroupId);

        HttpResponseMessage listResponse =
            await SendAsync(HttpMethod.Get, "/api/expenses", user.Token);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        ExpenseResponse[]? list = await listResponse.Content.ReadFromJsonAsync<ExpenseResponse[]>();
        Assert.NotNull(list);
        Assert.Contains(list, expense => expense.Id == created.Id);

        HttpResponseMessage detailsResponse =
            await SendAsync(HttpMethod.Get, $"/api/expenses/{created.Id}", user.Token);
        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        ExpenseResponse? details =
            await detailsResponse.Content.ReadFromJsonAsync<ExpenseResponse>();
        Assert.Equal(created.Id, details?.Id);

        HttpResponseMessage updateResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/expenses/{created.Id}",
            user.Token,
            new UpdateExpenseRequest
            {
                Description = "Compras atualizadas",
                Amount = 90.25m,
                Category = "Casa",
                Date = new DateOnly(2026, 12, 2),
                ResponsibleUserId = user.Id
            });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        ExpenseResponse? updated =
            await updateResponse.Content.ReadFromJsonAsync<ExpenseResponse>();
        Assert.NotNull(updated);
        Assert.Equal(90.25m, updated.Amount);
        Assert.Equal("Casa", updated.Category);

        HttpResponseMessage deleteResponse =
            await SendAsync(HttpMethod.Delete, $"/api/expenses/{created.Id}", user.Token);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        HttpResponseMessage afterDeleteResponse =
            await SendAsync(HttpMethod.Get, $"/api/expenses/{created.Id}", user.Token);
        Assert.Equal(HttpStatusCode.NotFound, afterDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task ExpenseAccess_IsLimitedToGroupMembersAndResponsibleMustBelong()
    {
        TestUser member = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(member);
        TestUser outsider = await RegisterAndLoginAsync();

        HttpResponseMessage invalidResponsibleResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            member.Token,
            NewExpenseRequest(group.Id, outsider.Id, "Deslocamento", 20m, "Transporte",
                new DateOnly(2026, 12, 3)));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponsibleResponse.StatusCode);

        ExpenseResponse expense = await CreateExpenseAsync(member, group.Id);

        HttpResponseMessage getResponse =
            await SendAsync(HttpMethod.Get, $"/api/expenses/{expense.Id}", outsider.Token);
        HttpResponseMessage updateResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/expenses/{expense.Id}",
            outsider.Token,
            new UpdateExpenseRequest
            {
                Description = "Alteração não autorizada",
                Amount = 30m,
                Category = "Casa",
                Date = new DateOnly(2026, 12, 4),
                ResponsibleUserId = outsider.Id
            });
        HttpResponseMessage deleteResponse =
            await SendAsync(HttpMethod.Delete, $"/api/expenses/{expense.Id}", outsider.Token);
        HttpResponseMessage listResponse =
            await SendAsync(HttpMethod.Get, "/api/expenses", outsider.Token);
        HttpResponseMessage summaryResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/expenses/summary/{group.Id}",
            outsider.Token);

        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, summaryResponse.StatusCode);

        ExpenseResponse[]? outsiderExpenses =
            await listResponse.Content.ReadFromJsonAsync<ExpenseResponse[]>();
        Assert.NotNull(outsiderExpenses);
        Assert.DoesNotContain(outsiderExpenses, item => item.Id == expense.Id);
    }

    [Fact]
    public async Task Summary_GroupsByCategoryAndMonthAndAppliesDateRange()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        await CreateExpenseAsync(
            user, group.Id, amount: 12.50m, category: "Mercado", date: new DateOnly(2026, 1, 5));
        await CreateExpenseAsync(
            user, group.Id, amount: 5m, category: "Mercado", date: new DateOnly(2026, 1, 20));
        await CreateExpenseAsync(
            user, group.Id, amount: 20m, category: "Casa", date: new DateOnly(2026, 2, 1));

        HttpResponseMessage allDatesResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/expenses/summary/{group.Id}",
            user.Token);
        Assert.Equal(HttpStatusCode.OK, allDatesResponse.StatusCode);

        ExpenseSummaryResponse? allDates =
            await allDatesResponse.Content.ReadFromJsonAsync<ExpenseSummaryResponse>();
        Assert.NotNull(allDates);
        Assert.Equal(37.50m, allDates.TotalAmount);
        Assert.Equal(2, allDates.ByCategory.Count);
        Assert.Equal(2, allDates.ByMonth.Count);
        Assert.Contains(allDates.ByCategory, category =>
            category.Category == "Mercado" && category.TotalAmount == 17.50m);

        HttpResponseMessage januaryResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/expenses/summary/{group.Id}?fromDate=2026-01-01&toDate=2026-01-31",
            user.Token);
        Assert.Equal(HttpStatusCode.OK, januaryResponse.StatusCode);
        ExpenseSummaryResponse? january =
            await januaryResponse.Content.ReadFromJsonAsync<ExpenseSummaryResponse>();
        Assert.NotNull(january);
        Assert.Equal(17.50m, january.TotalAmount);
        Assert.Single(january.ByMonth);
        Assert.Equal(1, january.ByMonth[0].Month);
    }

    [Fact]
    public async Task Create_RejectsZeroAmount()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);

        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            user.Token,
            NewExpenseRequest(
                group.Id,
                user.Id,
                "Valor inválido",
                0m,
                "Outros",
                new DateOnly(2026, 12, 5)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<TestUser> RegisterAndLoginAsync()
    {
        string email = $"user-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage registerResponse = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Expense User",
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
            new CreateGroupRequest { Name = "Despesas", InitialBalance = 0 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        GroupResponse? group = await response.Content.ReadFromJsonAsync<GroupResponse>(JsonOptions);
        Assert.NotNull(group);
        Assert.Equal(GroupMemberRole.Administrator, group.MemberRole);
        return group;
    }

    private async Task<ExpenseResponse> CreateExpenseAsync(
        TestUser user,
        Guid groupId,
        string description = "Despesa de teste",
        decimal amount = 10m,
        string category = "Outros",
        DateOnly? date = null)
    {
        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            user.Token,
            NewExpenseRequest(
                groupId,
                user.Id,
                description,
                amount,
                category,
                date ?? new DateOnly(2026, 12, 1)));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        ExpenseResponse? expense = await response.Content.ReadFromJsonAsync<ExpenseResponse>();
        Assert.NotNull(expense);
        return expense;
    }

    private static CreateExpenseRequest NewExpenseRequest(
        Guid groupId,
        Guid responsibleUserId,
        string description,
        decimal amount,
        string category,
        DateOnly date) =>
        new()
        {
            Description = description,
            Amount = amount,
            Category = category,
            Date = date,
            ResponsibleUserId = responsibleUserId,
            GroupId = groupId
        };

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
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }

    private sealed record TestUser(Guid Id, string Token);
}
