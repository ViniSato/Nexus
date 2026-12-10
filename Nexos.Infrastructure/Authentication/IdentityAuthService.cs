using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Nexos.Application.Authentication;
using Nexos.Infrastructure.Identity;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.Authentication;

public sealed class IdentityAuthService(
    UserManager<ApplicationUser> userManager,
    NexosDbContext dbContext,
    JwtSettings jwtSettings) : IAuthService
{
    public async Task<AuthenticationResult<UserResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string email = request.Email.Trim();
        ApplicationUser user = new()
        {
            Name = request.Name.Trim(),
            Email = email,
            UserName = email
        };

        IdentityResult result = await userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            return AuthenticationResult<UserResponse>.Failure(
                result.Errors.Select(error => new AuthenticationError(error.Code, error.Description)));
        }

        return AuthenticationResult<UserResponse>.Success(ToUserResponse(user));
    }

    public async Task<AuthenticationResult<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ApplicationUser? user = await userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null || !await userManager.CheckPasswordAsync(user, request.Password))
        {
            return AuthenticationResult<LoginResponse>.Failure(
            [
                new AuthenticationError("InvalidCredentials", "E-mail ou senha inválidos.")
            ]);
        }

        DateTimeOffset issuedAt = DateTimeOffset.UtcNow;
        DateTimeOffset expiresAt = issuedAt.Add(jwtSettings.TokenLifetime);
        string email = user.Email
            ?? throw new InvalidOperationException("An authenticated user must have an e-mail address.");

        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Name, user.Name),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        ];

        SigningCredentials credentials = new(
            jwtSettings.SigningKey,
            SecurityAlgorithms.HmacSha256);
        JwtSecurityToken token = new(
            issuer: jwtSettings.Issuer,
            audience: jwtSettings.Audience,
            claims: claims,
            notBefore: issuedAt.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return AuthenticationResult<LoginResponse>.Success(
            new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expiresAt));
    }

    public async Task<UserResponse?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        ApplicationUser? user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        return user is null ? null : ToUserResponse(user);
    }

    private static UserResponse ToUserResponse(ApplicationUser user)
    {
        string email = user.Email
            ?? throw new InvalidOperationException("A registered user must have an e-mail address.");

        return new UserResponse(user.Id, user.Name, email);
    }
}
