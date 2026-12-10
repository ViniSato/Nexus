using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Groups;

/// <summary>Código de convite utilizado para entrar em um grupo.</summary>
public sealed record JoinGroupRequest
{
    [Required]
    [StringLength(100, MinimumLength = 32)]
    public required string Code { get; init; }
}
