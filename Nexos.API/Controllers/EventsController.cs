using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.Events;

namespace Nexos.API.Controllers;

[ApiController]
[Authorize]
[Route("api/events")]
public sealed class EventsController(IEventService eventService) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Cadastra um compromisso em um grupo do usuário.")]
    [ProducesResponseType(typeof(EventResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        CreateEventRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        EventOperationResult<EventResponse> result =
            await eventService.CreateAsync(currentUserId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return ToActionResult(result.Error);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    [HttpGet]
    [EndpointSummary("Lista compromissos dos grupos dos quais o usuário é membro.")]
    [ProducesResponseType(typeof(IReadOnlyList<EventResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        IReadOnlyList<EventResponse> events =
            await eventService.GetForUserAsync(currentUserId, cancellationToken);

        return Ok(events);
    }

    [HttpGet("upcoming/{groupId:guid}")]
    [EndpointSummary("Lista os próximos compromissos do grupo em ordem cronológica.")]
    [ProducesResponseType(typeof(IReadOnlyList<EventResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUpcoming(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        EventOperationResult<IReadOnlyList<EventResponse>> result =
            await eventService.GetUpcomingForGroupAsync(
                currentUserId,
                groupId,
                cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Obtém um compromisso visível ao usuário.")]
    [ProducesResponseType(typeof(EventResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        EventResponse? calendarEvent =
            await eventService.GetByIdForUserAsync(currentUserId, id, cancellationToken);

        return calendarEvent is null ? NotFound() : Ok(calendarEvent);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Atualiza um compromisso visível ao usuário.")]
    [ProducesResponseType(typeof(EventResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateEventRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        EventOperationResult<EventResponse> result =
            await eventService.UpdateAsync(currentUserId, id, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Exclui um compromisso visível ao usuário.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        EventOperationResult<bool> result =
            await eventService.DeleteAsync(currentUserId, id, cancellationToken);

        return result.Succeeded ? NoContent() : ToActionResult(result.Error);
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private IActionResult ToActionResult(EventOperationError? error) =>
        error switch
        {
            EventOperationError.NotFound => NotFound(),
            EventOperationError.InvalidDateRange => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["endsAt"] = ["A data final deve ser igual ou posterior à data inicial."]
                })),
            _ => throw new InvalidOperationException("The event operation failed without an error.")
        };
}
