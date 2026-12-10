namespace Nexos.Application.Groups;

/// <summary>Código de convite de uso único e sua data de expiração.</summary>
public sealed record GroupInvitationResponse(string Code, DateTimeOffset ExpiresAt);
