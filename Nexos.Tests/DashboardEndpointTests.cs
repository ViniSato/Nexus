using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexos.Application.Authentication;
using Nexos.Application.Dashboard;
using Nexos.Application.Events;
using Nexos.Application.Expenses;
using Nexos.Application.FinancialPlanning;
using Nexos.Application.Groups;

namespace Nexos.Tests;

public sealed class DashboardEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetDashboard_ReturnsGroupSummaryAndFinancialEvolution()
    {
        TestUser administrator = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(administrator);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

        HttpResponseMessage settingsResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/groups/{group.Id}/financial-settings",
            administrator.Token,
            new UpdateFinancialSettingsRequest
            {
                InitialBalance = 1000m,
                InitialBalanceDate = today.AddDays(-1)
            });
        Assert.Equal(HttpStatusCode.OK, settingsResponse.StatusCode);

        HttpResponseMessage incomeResponse = await SendAsync(
            HttpMethod.Post,
            "/api/incomes",
            administrator.Token,
            new CreateIncomeRequest
            {
                Description = "Receita prevista",
                Amount = 400m,
                ExpectedDate = today,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, incomeResponse.StatusCode);

        HttpResponseMessage paidExpenseResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            administrator.Token,
            new CreateExpenseRequest
            {
                Description = "Aluguel",
                Amount = 50m,
                Category = "Moradia",
                Date = today,
                PaidDate = today,
                ResponsibleUserId = administrator.Id,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, paidExpenseResponse.StatusCode);

        HttpResponseMessage pendingExpenseResponse = await SendAsync(
            HttpMethod.Post,
            "/api/expenses",
            administrator.Token,
            new CreateExpenseRequest
            {
                Description = "Mercado",
                Amount = 25m,
                Category = "Alimentação",
                Date = today,
                ResponsibleUserId = administrator.Id,
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, pendingExpenseResponse.StatusCode);

        HttpResponseMessage eventResponse = await SendAsync(
            HttpMethod.Post,
            "/api/events",
            administrator.Token,
            new CreateEventRequest
            {
                Title = "Consulta",
                Description = "Consulta de rotina",
                StartsAt = DateTimeOffset.UtcNow.AddDays(1),
                EndsAt = DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
                GroupId = group.Id
            });
        Assert.Equal(HttpStatusCode.Created, eventResponse.StatusCode);

        TestUser member = await RegisterAndLoginAsync();
        GroupInvitationResponse invitation = await CreateInvitationAsync(
            group.Id,
            administrator.Token);
        HttpResponseMessage joinResponse = await SendAsync(
            HttpMethod.Post,
            "/api/groups/join",
            member.Token,
            new JoinGroupRequest { Code = invitation.Code });
        Assert.Equal(HttpStatusCode.OK, joinResponse.StatusCode);

        HttpResponseMessage dashboardResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/dashboard/{group.Id}",
            administrator.Token);
        Assert.True(
            dashboardResponse.StatusCode == HttpStatusCode.OK,
            await dashboardResponse.Content.ReadAsStringAsync());
        DashboardResponse? dashboard =
            await dashboardResponse.Content.ReadFromJsonAsync<DashboardResponse>(JsonOptions);

        Assert.NotNull(dashboard);
        Assert.Equal(group.Id, dashboard.GroupId);
        Assert.Equal(group.Name, dashboard.GroupName);
        Assert.Equal(2, dashboard.MemberCount);
        Assert.Equal(75m, dashboard.TotalExpensesThisMonth);
        Assert.Equal(400m, dashboard.ForecastIncomeThisMonth);
        Assert.Equal(1000m, dashboard.ConfiguredBalance);
        Assert.Equal(1325m, dashboard.ProjectedBalance);
        Assert.True(dashboard.IsEstimate);
        Assert.Single(dashboard.UpcomingEvents);
        Assert.Equal("Consulta", dashboard.UpcomingEvents[0].Title);
        Assert.Equal(2, dashboard.RecentExpenses.Count);
        Assert.Equal(2, dashboard.ExpensesByCategory.Count);
        Assert.Equal("Moradia", dashboard.ExpensesByCategory[0].Category);
        Assert.Equal(6, dashboard.FinancialEvolution.Count);
        Assert.Equal(dashboard.ProjectedBalance, dashboard.FinancialEvolution[0].ProjectedBalance);
        Assert.False(string.IsNullOrWhiteSpace(dashboard.Disclaimer));

        HttpResponseMessage projectionResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/financial-projection/{group.Id}?months=6",
            administrator.Token);
        Assert.Equal(HttpStatusCode.OK, projectionResponse.StatusCode);
        FinancialProjectionResponse? projection =
            await projectionResponse.Content.ReadFromJsonAsync<FinancialProjectionResponse>(
                JsonOptions);
        Assert.NotNull(projection);
        Assert.Equal(projection.Periods, dashboard.FinancialEvolution);

        HttpResponseMessage invalidPeriodResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/dashboard/{group.Id}?months=4",
            administrator.Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPeriodResponse.StatusCode);
    }

    [Fact]
    public async Task GetDashboard_ReturnsNotFoundForNonMembersAndUnauthorizedForAnonymousUsers()
    {
        TestUser member = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(member);
        TestUser outsider = await RegisterAndLoginAsync();

        HttpResponseMessage outsiderResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/dashboard/{group.Id}",
            outsider.Token);
        HttpResponseMessage anonymousResponse =
            await _client.GetAsync($"/api/dashboard/{group.Id}");

        Assert.Equal(HttpStatusCode.NotFound, outsiderResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private async Task<TestUser> RegisterAndLoginAsync()
    {
        string email = $"user-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage registerResponse = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Dashboard User",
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
            new CreateGroupRequest { Name = "Casa compartilhada", InitialBalance = 0m });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        GroupResponse? group = await response.Content.ReadFromJsonAsync<GroupResponse>(JsonOptions);
        Assert.NotNull(group);
        return group;
    }

    private async Task<GroupInvitationResponse> CreateInvitationAsync(Guid groupId, string token)
    {
        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            $"/api/groups/{groupId}/invite",
            token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        GroupInvitationResponse? invitation =
            await response.Content.ReadFromJsonAsync<GroupInvitationResponse>();
        Assert.NotNull(invitation);
        return invitation;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string? token = null,
        object? body = null)
    {
        using HttpRequestMessage request = new(method, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        return await _client.SendAsync(request);
    }

    private sealed record TestUser(Guid Id, string Token);
}
