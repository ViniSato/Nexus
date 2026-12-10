using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.Groups;

namespace Nexos.API.Controllers;

[ApiController]
[Authorize]
[Route("api/groups")]
public sealed class GroupsController(IGroupService groupService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        CreateGroupRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        GroupResponse group = await groupService.CreateAsync(userId, request, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { groupId = group.Id }, group);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<GroupResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        IReadOnlyList<GroupResponse> groups =
            await groupService.GetForUserAsync(userId, cancellationToken);

        return Ok(groups);
    }

    [HttpGet("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid groupId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        GroupResponse? group =
            await groupService.GetByIdForUserAsync(userId, groupId, cancellationToken);

        return group is null ? NotFound() : Ok(group);
    }

    [HttpGet("{groupId:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyList<GroupMemberResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMembers(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        IReadOnlyList<GroupMemberResponse>? members =
            await groupService.GetMembersForUserAsync(userId, groupId, cancellationToken);

        return members is null ? NotFound() : Ok(members);
    }

    [HttpPost("{groupId:guid}/invite")]
    [ProducesResponseType(typeof(GroupInvitationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateInvitation(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        GroupOperationResult<GroupInvitationResponse> result =
            await groupService.CreateInvitationAsync(userId, groupId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpPost("join")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Join(
        JoinGroupRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        GroupOperationResult<GroupResponse> result =
            await groupService.JoinAsync(userId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private IActionResult ToActionResult(GroupOperationError? error) =>
        error switch
        {
            GroupOperationError.NotFound => NotFound(),
            GroupOperationError.Forbidden => Forbid(),
            GroupOperationError.InvalidInvitationCode => BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Código de convite inválido ou expirado."
            }),
            GroupOperationError.AlreadyMember => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "O usuário já pertence a este grupo."
            }),
            _ => throw new InvalidOperationException("The group operation failed without an error.")
        };
}
