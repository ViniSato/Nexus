using Microsoft.AspNetCore.Identity;

namespace Nexos.Infrastructure.Identity;

internal sealed class RegistrationErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "Inclua pelo menos uma letra maiúscula (A–Z) na senha.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "Inclua pelo menos uma letra minúscula (a–z) na senha.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "Inclua pelo menos um número (0–9) na senha.");

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), "Inclua pelo menos um símbolo na senha.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"Use pelo menos {length} caracteres na senha.");

    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName), "O e-mail contém caracteres não aceitos para o login.");

    private static IdentityError Error(string code, string description) =>
        new() { Code = code, Description = description };
}
