namespace Nexos.Application.Authentication;

/// <summary>Erro de validação ou autenticação que pode ser informado ao cliente.</summary>
public sealed record AuthenticationError(string Code, string Description);
