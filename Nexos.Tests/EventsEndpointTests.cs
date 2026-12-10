using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexos.Application.Authentication;
using Nexos.Application.Events;
using Nexos.Application.Groups;
using Nexos.Domain.Enums;

namespace Nexos.Tests;

public sealed class EventsEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task EventCrud_ReturnsDtosAndNormalizesTimesToUtc()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        DateTimeOffset startsAt = new(2027, 1, 15, 10, 0, 0, TimeSpan.FromHours(3));
        DateTimeOffset endsAt = startsAt.AddHours(2);

        HttpResponseMessage createResponse = await SendAsync(
            HttpMethod.Post,
            "/api/events",
            user.Token,
            new CreateEventRequest
            {
                Title = "Consulta",
                Description = "Consulta medica",
                StartsAt = startsAt,
                EndsAt = endsAt,
                GroupId = group.Id
            });

        Assert.True(
            createResponse.StatusCode == HttpStatusCode.Created,
            await createResponse.Content.ReadAsStringAsync());
        Assert.NotNull(createResponse.Headers.Location);
        EventResponse? created = await createResponse.Content.ReadFromJsonAsync<EventResponse>();
        Assert.NotNull(created);
        Assert.Equal(user.Id, created.CreatedByUserId);
        Assert.Equal(group.Id, created.GroupId);
        Assert.Equal(TimeSpan.Zero, created.StartsAt.Offset);
        Assert.Equal(startsAt.ToUniversalTime(), created.StartsAt);
        Assert.Equal(endsAt.ToUniversalTime(), created.EndsAt);

        HttpResponseMessage listResponse =
            await SendAsync(HttpMethod.Get, "/api/events", user.Token);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        EventResponse[]? list = await listResponse.Content.ReadFromJsonAsync<EventResponse[]>();
        Assert.NotNull(list);
        Assert.Contains(list, calendarEvent => calendarEvent.Id == created.Id);
        Assert.Equal(
            TimeSpan.Zero,
            Assert.Single(list, calendarEvent => calendarEvent.Id == created.Id).StartsAt.Offset);

        HttpResponseMessage detailsResponse =
            await SendAsync(HttpMethod.Get, $"/api/events/{created.Id}", user.Token);
        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        EventResponse? details = await detailsResponse.Content.ReadFromJsonAsync<EventResponse>();
        Assert.Equal(created.Id, details?.Id);

        DateTimeOffset updatedStartsAt =
            new(2027, 1, 16, 12, 0, 0, TimeSpan.FromHours(-4));
        HttpResponseMessage updateResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/events/{created.Id}",
            user.Token,
            new UpdateEventRequest
            {
                Title = "Consulta atualizada",
                Description = null,
                StartsAt = updatedStartsAt
            });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        EventResponse? updated = await updateResponse.Content.ReadFromJsonAsync<EventResponse>();
        Assert.NotNull(updated);
        Assert.Equal("Consulta atualizada", updated.Title);
        Assert.Null(updated.Description);
        Assert.Null(updated.EndsAt);
        Assert.Equal(TimeSpan.Zero, updated.StartsAt.Offset);
        Assert.Equal(updatedStartsAt.ToUniversalTime(), updated.StartsAt);
        Assert.Equal(user.Id, updated.CreatedByUserId);

        HttpResponseMessage deleteResponse =
            await SendAsync(HttpMethod.Delete, $"/api/events/{created.Id}", user.Token);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        HttpResponseMessage afterDeleteResponse =
            await SendAsync(HttpMethod.Get, $"/api/events/{created.Id}", user.Token);
        Assert.Equal(HttpStatusCode.NotFound, afterDeleteResponse.StatusCode);
    }

    [Fact]
    public async Task NonMembers_CannotCreateReadUpdateDeleteOrListUpcomingEvents()
    {
        TestUser member = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(member);
        TestUser outsider = await RegisterAndLoginAsync();
        DateTimeOffset startsAt = DateTimeOffset.UtcNow.AddDays(1);

        HttpResponseMessage createAsOutsider = await SendAsync(
            HttpMethod.Post,
            "/api/events",
            outsider.Token,
            NewEventRequest(group.Id, "Nao autorizado", startsAt));
        Assert.Equal(HttpStatusCode.NotFound, createAsOutsider.StatusCode);

        EventResponse calendarEvent =
            await CreateEventAsync(member, group.Id, "Encontro", startsAt);

        HttpResponseMessage detailsResponse =
            await SendAsync(HttpMethod.Get, $"/api/events/{calendarEvent.Id}", outsider.Token);
        HttpResponseMessage updateResponse = await SendAsync(
            HttpMethod.Put,
            $"/api/events/{calendarEvent.Id}",
            outsider.Token,
            new UpdateEventRequest
            {
                Title = "Alteracao indevida",
                StartsAt = startsAt.AddHours(1)
            });
        HttpResponseMessage deleteResponse =
            await SendAsync(HttpMethod.Delete, $"/api/events/{calendarEvent.Id}", outsider.Token);
        HttpResponseMessage listResponse =
            await SendAsync(HttpMethod.Get, "/api/events", outsider.Token);
        HttpResponseMessage upcomingResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/events/upcoming/{group.Id}",
            outsider.Token);

        Assert.Equal(HttpStatusCode.NotFound, detailsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, updateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, upcomingResponse.StatusCode);

        EventResponse[]? outsiderEvents =
            await listResponse.Content.ReadFromJsonAsync<EventResponse[]>();
        Assert.NotNull(outsiderEvents);
        Assert.DoesNotContain(outsiderEvents, item => item.Id == calendarEvent.Id);
    }

    [Fact]
    public async Task UpcomingEvents_ExcludesPastEventsAndOrdersByStartTime()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        EventResponse later = await CreateEventAsync(
            user, group.Id, "Mais tarde", now.AddHours(5));
        await CreateEventAsync(user, group.Id, "Passado", now.AddHours(-2));
        EventResponse sooner = await CreateEventAsync(
            user, group.Id, "Em breve", now.AddHours(2));

        HttpResponseMessage response = await SendAsync(
            HttpMethod.Get,
            $"/api/events/upcoming/{group.Id}",
            user.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        EventResponse[]? upcoming = await response.Content.ReadFromJsonAsync<EventResponse[]>();
        Assert.NotNull(upcoming);
        Assert.Equal([sooner.Id, later.Id], upcoming.Select(item => item.Id));
        Assert.All(upcoming, item => Assert.True(item.StartsAt >= now));
    }

    [Fact]
    public async Task Create_RejectsEndBeforeStart()
    {
        TestUser user = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(user);
        DateTimeOffset startsAt = DateTimeOffset.UtcNow.AddDays(1);

        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            "/api/events",
            user.Token,
            new CreateEventRequest
            {
                Title = "Intervalo invalido",
                StartsAt = startsAt,
                EndsAt = startsAt.AddMinutes(-1),
                GroupId = group.Id
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<TestUser> RegisterAndLoginAsync()
    {
        string email = $"user-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage registerResponse = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Event User",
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
            new CreateGroupRequest { Name = "Agenda", InitialBalance = 0 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        GroupResponse? group = await response.Content.ReadFromJsonAsync<GroupResponse>(JsonOptions);
        Assert.NotNull(group);
        Assert.Equal(GroupMemberRole.Administrator, group.MemberRole);
        return group;
    }

    private async Task<EventResponse> CreateEventAsync(
        TestUser user,
        Guid groupId,
        string title,
        DateTimeOffset startsAt,
        DateTimeOffset? endsAt = null)
    {
        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            "/api/events",
            user.Token,
            NewEventRequest(groupId, title, startsAt, endsAt));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        EventResponse? calendarEvent =
            await response.Content.ReadFromJsonAsync<EventResponse>();
        Assert.NotNull(calendarEvent);
        return calendarEvent;
    }

    private static CreateEventRequest NewEventRequest(
        Guid groupId,
        string title,
        DateTimeOffset startsAt,
        DateTimeOffset? endsAt = null) =>
        new()
        {
            Title = title,
            StartsAt = startsAt,
            EndsAt = endsAt,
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
