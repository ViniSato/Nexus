namespace Nexos.Application.Authentication;

/// <summary>Token de acesso e instante de expiração retornados após o login.</summary>
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);
