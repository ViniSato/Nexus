using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Nexos.Application.Authentication;
using Nexos.Infrastructure.Identity;

namespace Nexos.Tests;

public sealed class AuthenticationEndpointTests(NexosApiFactory factory)
    : IClassFixture<NexosApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Register_ReturnsCreatedUserWithoutSensitiveFields()
    {
        string email = NewEmail();
        HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Alex Example",
                Email = email,
                Password = "Nexos!Pass123"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        string body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securitystamp", body, StringComparison.OrdinalIgnoreCase);

        UserResponse? user = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(user);
        Assert.Equal("Alex Example", user.Name);
        Assert.Equal(email, user.Email);

        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        UserManager<ApplicationUser> userManager =
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser? identityUser = await userManager.FindByEmailAsync(email);

        Assert.NotNull(identityUser);
        Assert.NotNull(identityUser.PasswordHash);
        Assert.True(await userManager.CheckPasswordAsync(identityUser, "Nexos!Pass123"));
    }

    [Fact]
    public async Task Register_WithInvalidEmail_ReturnsBadRequest()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Alex Example",
                Email = "not-an-email",
                Password = "Nexos!Pass123"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_MissingUppercaseExplainsRuleAndAllowsCorrectedRegistration()
    {
        string email = NewEmail();
        using var rejected = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Name = "Alex", Email = email, Password = "example-test-41!" });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        JsonElement body = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        var error = Assert.Single(body.GetProperty("errors").GetProperty("password").EnumerateArray());
        Assert.Contains("maiúscula", error.GetString());
        await RegisterAsync(email);
    }

    [Fact]
    public async Task Login_ReturnsJwtThatGrantsAccessToCurrentUser()
    {
        string email = NewEmail();
        await RegisterAsync(email);

        HttpResponseMessage loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest
            {
                Email = email,
                Password = "Nexos!Pass123"
            });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        LoginResponse? login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        Assert.True(login.ExpiresAt > DateTimeOffset.UtcNow);

        using HttpRequestMessage request = new(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        HttpResponseMessage meResponse = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        UserResponse? user = await meResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(user);
        Assert.Equal(email, user.Email);
        Assert.Equal("Alex Example", user.Name);

        using HttpRequestMessage groups = new(HttpMethod.Get, "/api/groups");
        groups.Headers.Authorization = request.Headers.Authorization;
        using var groupList = await _client.SendAsync(groups);
        Assert.Equal(HttpStatusCode.OK, groupList.StatusCode);
        Assert.Empty((await groupList.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        HttpResponseMessage response = await _client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task RegisterAsync(string email)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest
            {
                Name = "Alex Example",
                Email = email,
                Password = "Nexos!Pass123"
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";
}
