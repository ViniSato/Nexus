using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.Authentication;

namespace Nexos.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        AuthenticationResult<UserResponse> result =
            await authService.RegisterAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "E-mail já cadastrado."
                });
            }

            return BadRequest(new ValidationProblemDetails(ToValidationErrors(result.Errors))
            {
                Title = "Confira os dados do cadastro."
            });
        }

        return CreatedAtAction(nameof(Me), value: result.Value);
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        AuthenticationResult<LoginResponse> result =
            await authService.LoginAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Credenciais inválidas."
            });
        }

        return Ok(result.Value);
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken cancellationToken)
    {
        string? subject = User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!Guid.TryParse(subject, out Guid userId))
        {
            return Unauthorized();
        }

        UserResponse? user = await authService.GetCurrentUserAsync(userId, cancellationToken);

        return user is null ? Unauthorized() : Ok(user);
    }

    private static Dictionary<string, string[]> ToValidationErrors(
        IReadOnlyList<AuthenticationError> errors)
    {
        return errors
            .GroupBy(error => error.Code switch
            {
                "InvalidEmail" or "InvalidUserName" or "DuplicateEmail" or "DuplicateUserName" => "email",
                _ when error.Code.StartsWith("Password", StringComparison.Ordinal) => "password",
                _ => "general"
            })
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.Description).ToArray());
    }
}
