using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Authentication;

/// <summary>Dados necessários para criar uma conta Nexos.</summary>
public sealed record RegisterRequest
{
    [Required(ErrorMessage = "Informe seu nome.")]
    [StringLength(100, ErrorMessage = "O nome deve ter até 100 caracteres.")]
    public required string Name { get; init; }

    [Required(ErrorMessage = "Informe seu e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [StringLength(256, ErrorMessage = "O e-mail deve ter até 256 caracteres.")]
    public required string Email { get; init; }

    [Required(ErrorMessage = "Informe uma senha.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "A senha deve ter entre 8 e 128 caracteres.")]
    public required string Password { get; init; }
}
