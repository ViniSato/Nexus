using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Groups;

/// <summary>Dados para criar um grupo compartilhado.</summary>
public sealed record CreateGroupRequest
{
    [Required]
    [StringLength(100)]
    public required string Name { get; init; }

    [Range(
        typeof(decimal),
        "-9999999999999999.99",
        "9999999999999999.99",
        ParseLimitsInInvariantCulture = true)]
    public required decimal InitialBalance { get; init; }
}
