using Nexos.Domain.Enums;

namespace Nexos.Application.Groups;

/// <summary>Exibe o nome e o papel de uma pessoa pertencente a um grupo.</summary>
public sealed record GroupMemberResponse(string Name, GroupMemberRole Role, Guid UserId, decimal OpeningBalance);
