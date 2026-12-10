namespace Nexos.Application.Authentication;

/// <summary>Informações públicas e não sensíveis de um usuário.</summary>
public sealed record UserResponse(Guid Id, string Name, string Email);
