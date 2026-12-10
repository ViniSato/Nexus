using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Authentication;

/// <summary>Dados necessários para criar uma conta Nexos.</summary>
public sealed record RegisterRequest
{
    [Required]
    [StringLength(100)]
    public required string Name { get; init; }

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public required string Email { get; init; }

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public required string Password { get; init; }
}
