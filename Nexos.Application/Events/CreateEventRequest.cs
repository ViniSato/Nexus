using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Events;

/// <summary>Dados para criar um compromisso em um grupo.</summary>
public sealed record CreateEventRequest : IValidatableObject
{
    [Required]
    [StringLength(200)]
    public required string Title { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }

    [Required]
    public required DateTimeOffset StartsAt { get; init; }

    public DateTimeOffset? EndsAt { get; init; }

    [Required]
    public required Guid GroupId { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndsAt.HasValue && EndsAt.Value < StartsAt)
        {
            yield return new ValidationResult(
                "A data final deve ser igual ou posterior à data inicial.",
                [nameof(EndsAt)]);
        }
    }
}
