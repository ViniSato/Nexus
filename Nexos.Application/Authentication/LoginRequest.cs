using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Authentication;

/// <summary>Credenciais utilizadas para autenticar uma conta Nexos.</summary>
public sealed record LoginRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public required string Email { get; init; }

    [Required]
    [StringLength(128, MinimumLength = 1)]
    public required string Password { get; init; }
}
