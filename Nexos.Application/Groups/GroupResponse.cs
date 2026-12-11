using Nexos.Domain.Enums;

namespace Nexos.Application.Groups;

/// <summary>Dados de um grupo ao qual o usuário autenticado pertence.</summary>
public sealed record GroupResponse(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    decimal InitialBalance,
    GroupMemberRole MemberRole,
    DateOnly InitialBalanceDate,
    decimal SharedOpeningBalance);
