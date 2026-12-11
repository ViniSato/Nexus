using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Nexos.Application.Groups;
using Nexos.Domain.Entities;
using Nexos.Domain.Enums;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure.Groups;

public sealed class GroupService(NexosDbContext dbContext) : IGroupService
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    public async Task<GroupResponse> CreateAsync(
        Guid userId,
        CreateGroupRequest request,
        CancellationToken cancellationToken)
    {
        Group group = new()
        {
            Name = request.Name.Trim(),
            InitialBalance = request.InitialBalance,
            InitialBalanceDate = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        GroupMember administrator = new()
        {
            GroupId = group.Id,
            UserId = userId,
            Role = GroupMemberRole.Administrator
        };

        dbContext.Groups.Add(group);
        dbContext.GroupMembers.Add(administrator);
        dbContext.FinancialCategories.AddRange(FinancialCategory.CreatePresets(group.Id));
        await dbContext.SaveChangesAsync(cancellationToken);

        return new GroupResponse(group.Id, group.Name, group.CreatedAt, group.InitialBalance,
            administrator.Role, group.InitialBalanceDate, group.InitialBalance);
    }

    public async Task<IReadOnlyList<GroupResponse>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await dbContext.GroupMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .OrderBy(member => member.Group.Name)
            .Select(member => new GroupResponse(
                member.Group.Id,
                member.Group.Name,
                member.Group.CreatedAt,
                member.Group.InitialBalance,
                member.Role,
                member.Group.InitialBalanceDate,
                member.Group.InitialBalance - member.Group.Members.Sum(m => m.OpeningBalance)))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<GroupResponse?> GetByIdForUserAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        return await dbContext.GroupMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId && member.GroupId == groupId)
            .Select(member => new GroupResponse(
                member.Group.Id,
                member.Group.Name,
                member.Group.CreatedAt,
                member.Group.InitialBalance,
                member.Role,
                member.Group.InitialBalanceDate,
                member.Group.InitialBalance - member.Group.Members.Sum(m => m.OpeningBalance)))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupMemberResponse>?> GetMembersForUserAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        bool isGroupMember = await dbContext.GroupMembers
            .AsNoTracking()
            .AnyAsync(
                member => member.UserId == userId && member.GroupId == groupId,
                cancellationToken);

        if (!isGroupMember)
        {
            return null;
        }

        return await dbContext.GroupMembers
            .AsNoTracking()
            .Where(member => member.GroupId == groupId)
            .Join(
                dbContext.Users.AsNoTracking(),
                member => member.UserId,
                user => user.Id,
                (member, user) => new { member.UserId, user.Name, member.Role, member.OpeningBalance })
            .OrderBy(member => member.Name)
            .ThenBy(member => member.Role)
            .ThenBy(member => member.UserId)
            .Select(member => new GroupMemberResponse(member.Name, member.Role, member.UserId, member.OpeningBalance))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<GroupOperationResult<GroupInvitationResponse>> CreateInvitationAsync(
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        GroupMember? membership = await dbContext.GroupMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                member => member.GroupId == groupId && member.UserId == userId,
                cancellationToken);

        if (membership is null)
        {
            return GroupOperationResult<GroupInvitationResponse>.Failure(
                GroupOperationError.NotFound);
        }

        if (membership.Role != GroupMemberRole.Administrator)
        {
            return GroupOperationResult<GroupInvitationResponse>.Failure(
                GroupOperationError.Forbidden);
        }

        string code = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        DateTimeOffset expiresAt = createdAt.Add(InvitationLifetime);

        GroupInvitation invitation = new()
        {
            GroupId = groupId,
            CreatedByUserId = userId,
            CodeHash = HashCode(code),
            CreatedAt = createdAt,
            ExpiresAt = expiresAt
        };

        dbContext.GroupInvitations.Add(invitation);
        await dbContext.SaveChangesAsync(cancellationToken);

        return GroupOperationResult<GroupInvitationResponse>.Success(
            new GroupInvitationResponse(code, expiresAt));
    }

    public async Task<GroupOperationResult<GroupResponse>> JoinAsync(
        Guid userId,
        JoinGroupRequest request,
        CancellationToken cancellationToken)
    {
        string codeHash = HashCode(request.Code);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        GroupInvitation? invitation = await dbContext.GroupInvitations
            .Include(candidate => candidate.Group)
            .SingleOrDefaultAsync(candidate => candidate.CodeHash == codeHash, cancellationToken);

        if (invitation is null
            || invitation.UsedAt is not null
            || invitation.ExpiresAt <= now)
        {
            return GroupOperationResult<GroupResponse>.Failure(
                GroupOperationError.InvalidInvitationCode);
        }

        bool isAlreadyMember = await dbContext.GroupMembers
            .AnyAsync(
                member => member.GroupId == invitation.GroupId && member.UserId == userId,
                cancellationToken);

        if (isAlreadyMember)
        {
            return GroupOperationResult<GroupResponse>.Failure(GroupOperationError.AlreadyMember);
        }

        invitation.UsedAt = now;

        GroupMember member = new()
        {
            GroupId = invitation.GroupId,
            UserId = userId,
            Role = GroupMemberRole.Member
        };

        dbContext.GroupMembers.Add(member);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return GroupOperationResult<GroupResponse>.Failure(
                GroupOperationError.InvalidInvitationCode);
        }

        return GroupOperationResult<GroupResponse>.Success(
            (await GetByIdForUserAsync(userId, invitation.GroupId, cancellationToken))!);
    }

    private static string HashCode(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
