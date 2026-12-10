namespace Nexos.Application.Groups;

public interface IGroupService
{
    Task<GroupResponse> CreateAsync(
        Guid userId,
        CreateGroupRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GroupResponse>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<GroupResponse?> GetByIdForUserAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GroupMemberResponse>?> GetMembersForUserAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<GroupOperationResult<GroupInvitationResponse>> CreateInvitationAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken);

    Task<GroupOperationResult<GroupResponse>> JoinAsync(
        Guid userId,
        JoinGroupRequest request,
        CancellationToken cancellationToken);
}
