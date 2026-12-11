using Nexos.Domain.Enums;

namespace Nexos.Domain.Entities;

public sealed class GroupMember
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid GroupId { get; set; }

    public Guid UserId { get; set; }

    public decimal OpeningBalance { get; set; }

    public GroupMemberRole Role { get; set; } = GroupMemberRole.Member;

    public Group Group { get; set; } = null!;
}
