using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.Expenses;

namespace Nexos.API.Controllers;

[ApiController]
[Authorize]
[Route("api/expenses")]
public sealed class ExpensesController(IExpenseService expenseService) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Cadastra uma despesa em um grupo do usuário.")]
    [ProducesResponseType(typeof(ExpenseResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        CreateExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        ExpenseOperationResult<ExpenseResponse> result =
            await expenseService.CreateAsync(currentUserId, request, cancellationToken);

        if (!result.Succeeded)
        {
            return ToActionResult(result.Error);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    [HttpGet]
    [EndpointSummary("Lista despesas dos grupos dos quais o usuário é membro.")]
    [ProducesResponseType(typeof(IReadOnlyList<ExpenseResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        IReadOnlyList<ExpenseResponse> expenses =
            await expenseService.GetForUserAsync(currentUserId, cancellationToken);

        return Ok(expenses);
    }

    [HttpGet("summary/{groupId:guid}")]
    [EndpointSummary("Resume despesas do grupo por categoria e mês.")]
    [ProducesResponseType(typeof(ExpenseSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSummary(
        Guid groupId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        ExpenseOperationResult<ExpenseSummaryResponse> result =
            await expenseService.GetSummaryAsync(
                currentUserId,
                groupId,
                fromDate,
                toDate,
                cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Obtém uma despesa visível ao usuário.")]
    [ProducesResponseType(typeof(ExpenseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        ExpenseResponse? expense =
            await expenseService.GetByIdForUserAsync(currentUserId, id, cancellationToken);

        return expense is null ? NotFound() : Ok(expense);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Atualiza uma despesa visível ao usuário.")]
    [ProducesResponseType(typeof(ExpenseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        ExpenseOperationResult<ExpenseResponse> result =
            await expenseService.UpdateAsync(currentUserId, id, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Exclui uma despesa visível ao usuário.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid currentUserId))
        {
            return Unauthorized();
        }

        ExpenseOperationResult<bool> result =
            await expenseService.DeleteAsync(currentUserId, id, cancellationToken);

        return result.Succeeded ? NoContent() : ToActionResult(result.Error);
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private IActionResult ToActionResult(ExpenseOperationError? error) =>
        error switch
        {
            ExpenseOperationError.NotFound or ExpenseOperationError.GroupNotFound => NotFound(),
            ExpenseOperationError.InvalidCategory => Problem(statusCode: 400, title: "Selecione uma categoria de despesa do grupo."),
            ExpenseOperationError.InvalidOwner => Problem(statusCode: 400, title: "O titular deve pertencer ao grupo."),
            ExpenseOperationError.ResponsibleUserNotMember =>
                BadRequest(new ValidationProblemDetails(
                    new Dictionary<string, string[]>
                    {
                        ["responsibleUserId"] = ["O usuário responsável deve pertencer ao grupo."]
                    })),
            ExpenseOperationError.InvalidDateRange => BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "A data inicial deve ser anterior ou igual à data final."
            }),
            ExpenseOperationError.InvalidPaidDate => BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "A data de pagamento não pode estar no futuro."
            }),
            ExpenseOperationError.RecurringExpenseNotFound => NotFound(),
            ExpenseOperationError.InvalidRecurringOccurrence => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["date"] = ["A data da despesa não corresponde a uma ocorrência da recorrência."]
                })),
            ExpenseOperationError.DuplicateRecurringOccurrence => Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Já existe uma despesa efetiva para esta ocorrência recorrente."
            }),
            _ => throw new InvalidOperationException("The expense operation failed without an error.")
        };
}
