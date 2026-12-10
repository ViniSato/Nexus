namespace Nexos.Application.Authentication;

public interface IAuthService
{
    Task<AuthenticationResult<UserResponse>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken);

    Task<AuthenticationResult<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken);

    Task<UserResponse?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);
}
