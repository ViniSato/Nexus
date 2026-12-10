using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nexos.Application.Authentication;
using Nexos.Application.Groups;
using Nexos.Domain.Enums;

namespace Nexos.Tests;

public sealed class GroupEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CreateGroup_AddsCreatorAsAdministrator_AndListsMembership()
    {
        TestUser user = await RegisterAndLoginAsync();

        HttpResponseMessage createResponse = await SendAsync(
            HttpMethod.Post,
            "/api/groups",
            user.Token,
            new CreateGroupRequest { Name = "Casa", InitialBalance = 1250.50m });

        Assert.True(
            createResponse.StatusCode == HttpStatusCode.Created,
            await createResponse.Content.ReadAsStringAsync());
        Assert.NotNull(createResponse.Headers.Location);

        GroupResponse? created = await createResponse.Content.ReadFromJsonAsync<GroupResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Casa", created.Name);
        Assert.Equal(1250.50m, created.InitialBalance);
        Assert.Equal(GroupMemberRole.Administrator, created.MemberRole);

        HttpResponseMessage listResponse = await SendAsync(HttpMethod.Get, "/api/groups", user.Token);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        GroupResponse[]? groups = await listResponse.Content.ReadFromJsonAsync<GroupResponse[]>(JsonOptions);
        Assert.NotNull(groups);
        Assert.Contains(groups, group => group.Id == created.Id);
    }

    [Fact]
    public async Task NonMembers_CannotViewGroupOrCreateItsInvitations()
    {
        TestUser administrator = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(administrator);
        TestUser outsider = await RegisterAndLoginAsync();

        HttpResponseMessage detailsResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/groups/{group.Id}",
            outsider.Token);
        HttpResponseMessage inviteResponse = await SendAsync(
            HttpMethod.Post,
            $"/api/groups/{group.Id}/invite",
            outsider.Token);
        HttpResponseMessage membersResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/groups/{group.Id}/members",
            outsider.Token);
        HttpResponseMessage listResponse = await SendAsync(
            HttpMethod.Get,
            "/api/groups",
            outsider.Token);

        Assert.Equal(HttpStatusCode.NotFound, detailsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inviteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, membersResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        GroupResponse[]? groups = await listResponse.Content.ReadFromJsonAsync<GroupResponse[]>(JsonOptions);
        Assert.NotNull(groups);
        Assert.DoesNotContain(groups, listedGroup => listedGroup.Id == group.Id);
    }

    [Fact]
    public async Task GroupMembers_AreVisibleToMembersWithTheirNamesAndRoles()
    {
        TestUser administrator = await RegisterAndLoginAsync("Ana");
        GroupResponse group = await CreateGroupAsync(administrator);
        GroupInvitationResponse invitation =
            await CreateInvitationAsync(group.Id, administrator.Token);
        TestUser member = await RegisterAndLoginAsync("Bia");

        HttpResponseMessage joinResponse = await SendAsync(
            HttpMethod.Post,
            "/api/groups/join",
            member.Token,
            new JoinGroupRequest { Code = invitation.Code });
        Assert.Equal(HttpStatusCode.OK, joinResponse.StatusCode);

        HttpResponseMessage membersResponse = await SendAsync(
            HttpMethod.Get,
            $"/api/groups/{group.Id}/members",
            member.Token);

        Assert.True(
            membersResponse.StatusCode == HttpStatusCode.OK,
            await membersResponse.Content.ReadAsStringAsync());
        GroupMemberResponse[]? members =
            await membersResponse.Content.ReadFromJsonAsync<GroupMemberResponse[]>(JsonOptions);
        Assert.NotNull(members);
        Assert.Collection(
            members,
            first =>
            {
                Assert.Equal("Ana", first.Name);
                Assert.Equal(GroupMemberRole.Administrator, first.Role);
            },
            second =>
            {
                Assert.Equal("Bia", second.Name);
                Assert.Equal(GroupMemberRole.Member, second.Role);
            });
    }

    [Fact]
    public async Task Invitation_IsSingleUse_AndJoiningAddsMemberOnlyOnce()
    {
        TestUser administrator = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(administrator);
        GroupInvitationResponse invitation = await CreateInvitationAsync(group.Id, administrator.Token);
        TestUser member = await RegisterAndLoginAsync();

        HttpResponseMessage joinResponse = await SendAsync(
            HttpMethod.Post,
            "/api/groups/join",
            member.Token,
            new JoinGroupRequest { Code = invitation.Code });

        Assert.Equal(HttpStatusCode.OK, joinResponse.StatusCode);
        GroupResponse? joinedGroup =
            await joinResponse.Content.ReadFromJsonAsync<GroupResponse>(JsonOptions);
        Assert.NotNull(joinedGroup);
        Assert.Equal(group.Id, joinedGroup.Id);
        Assert.Equal(GroupMemberRole.Member, joinedGroup.MemberRole);

        GroupInvitationResponse anotherInvitation =
            await CreateInvitationAsync(group.Id, administrator.Token);
        HttpResponseMessage duplicateJoinResponse = await SendAsync(
            HttpMethod.Post,
            "/api/groups/join",
            member.Token,
            new JoinGroupRequest { Code = anotherInvitation.Code });

        Assert.Equal(HttpStatusCode.Conflict, duplicateJoinResponse.StatusCode);
    }

    [Fact]
    public async Task OnlyAdministrators_CanCreateInvitations()
    {
        TestUser administrator = await RegisterAndLoginAsync();
        GroupResponse group = await CreateGroupAsync(administrator);
        GroupInvitationResponse invitation = await CreateInvitationAsync(group.Id, administrator.Token);
        TestUser member = await RegisterAndLoginAsync();

        HttpResponseMessage joinResponse = await SendAsync(
            HttpMethod.Post,
            "/api/groups/join",
            member.Token,
            new JoinGroupRequest { Code = invitation.Code });
        Assert.Equal(HttpStatusCode.OK, joinResponse.StatusCode);

        HttpResponseMessage memberInviteResponse = await SendAsync(
            HttpMethod.Post,
            $"/api/groups/{group.Id}/invite",
            member.Token);

        Assert.Equal(HttpStatusCode.Forbidden, memberInviteResponse.StatusCode);
    }

    [Fact]
    public async Task GroupEndpoints_RequireAuthentication()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/groups",
            new CreateGroupRequest { Name = "Casa", InitialBalance = 0 });
        HttpResponseMessage membersResponse = await _client.GetAsync(
            $"/api/groups/{Guid.NewGuid()}/members");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, membersResponse.StatusCode);
    }

    private async Task<TestUser> RegisterAndLoginAsync(string name = "Member Example")
    {
        string email = $"user-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage registerResponse = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = name,
                Email = email,
                Password = "Nexos!Pass123"
            });
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        HttpResponseMessage loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = email, Password = "Nexos!Pass123" });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        LoginResponse? login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        return new TestUser(email, login.AccessToken, name);
    }

    private async Task<GroupResponse> CreateGroupAsync(TestUser user)
    {
        HttpResponseMessage response = await SendAsync(
            HttpMethod.Post,
            "/api/groups",
            user.Token,
            new CreateGroupRequest { Name = "Casa", InitialBalance = 0 });
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            await response.Content.ReadAsStringAsync());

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
        Assert.Equal(43, invitation.Code.Length);
        Assert.InRange(
            invitation.ExpiresAt,
            DateTimeOffset.UtcNow.AddDays(6),
            DateTimeOffset.UtcNow.AddDays(7));
        return invitation;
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
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }

    private sealed record TestUser(string Email, string Token, string Name);
}
