using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.FinancialPlanning;

namespace Nexos.API.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class FinancialPlanningController(
    IFinancialPlanningService financialPlanningService) : ControllerBase
{
    [HttpPost("incomes")]
    [EndpointSummary("Cadastra uma receita prevista para um grupo.")]
    [ProducesResponseType(typeof(IncomeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateIncome(
        CreateIncomeRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<IncomeResponse> result =
            await financialPlanningService.CreateIncomeAsync(userId, request, cancellationToken);
        if (!result.Succeeded)
        {
            return ToActionResult(result.Error);
        }

        return CreatedAtAction(nameof(GetIncomes), result.Value);
    }

    [HttpGet("incomes")]
    [EndpointSummary("Lista receitas previstas dos grupos do usuário.")]
    [ProducesResponseType(typeof(IReadOnlyList<IncomeResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIncomes(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        IReadOnlyList<IncomeResponse> incomes =
            await financialPlanningService.GetIncomesAsync(userId, cancellationToken);
        return Ok(incomes);
    }

    [HttpPut("incomes/{id:guid}")]
    [EndpointSummary("Atualiza uma receita prevista visível ao usuário.")]
    [ProducesResponseType(typeof(IncomeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateIncome(
        Guid id,
        UpdateIncomeRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<IncomeResponse> result =
            await financialPlanningService.UpdateIncomeAsync(userId, id, request, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpDelete("incomes/{id:guid}")]
    [EndpointSummary("Exclui uma receita prevista sem recebimentos realizados.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteIncome(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<bool> result =
            await financialPlanningService.DeleteIncomeAsync(userId, id, cancellationToken);
        return result.Succeeded ? NoContent() : ToActionResult(result.Error);
    }

    [HttpPost("incomes/{incomeId:guid}/realizations")]
    [EndpointSummary("Registra o recebimento de uma ocorrência de receita.")]
    [ProducesResponseType(typeof(IncomeRealizationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateIncomeRealization(
        Guid incomeId,
        CreateIncomeRealizationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<IncomeRealizationResponse> result =
            await financialPlanningService.CreateIncomeRealizationAsync(
                userId,
                incomeId,
                request,
                cancellationToken);
        if (!result.Succeeded)
        {
            return ToActionResult(result.Error);
        }

        return CreatedAtAction(
            nameof(GetIncomeRealizations),
            new { incomeId },
            result.Value);
    }

    [HttpGet("incomes/{incomeId:guid}/realizations")]
    [EndpointSummary("Lista recebimentos realizados para as ocorrências de uma receita.")]
    [ProducesResponseType(typeof(IReadOnlyList<IncomeRealizationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIncomeRealizations(
        Guid incomeId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<IReadOnlyList<IncomeRealizationResponse>> result =
            await financialPlanningService.GetIncomeRealizationsAsync(
                userId,
                incomeId,
                cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpPost("recurring-expenses")]
    [EndpointSummary("Cadastra uma despesa recorrente prevista para um grupo.")]
    [ProducesResponseType(typeof(RecurringExpenseResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateRecurringExpense(
        CreateRecurringExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<RecurringExpenseResponse> result =
            await financialPlanningService.CreateRecurringExpenseAsync(
                userId,
                request,
                cancellationToken);
        if (!result.Succeeded)
        {
            return ToActionResult(result.Error);
        }

        return CreatedAtAction(nameof(GetRecurringExpenses), result.Value);
    }

    [HttpGet("recurring-expenses")]
    [EndpointSummary("Lista despesas recorrentes dos grupos do usuário.")]
    [ProducesResponseType(typeof(IReadOnlyList<RecurringExpenseResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecurringExpenses(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        IReadOnlyList<RecurringExpenseResponse> expenses =
            await financialPlanningService.GetRecurringExpensesAsync(userId, cancellationToken);
        return Ok(expenses);
    }

    [HttpPut("recurring-expenses/{id:guid}")]
    [EndpointSummary("Atualiza uma despesa recorrente visível ao usuário.")]
    [ProducesResponseType(typeof(RecurringExpenseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRecurringExpense(
        Guid id,
        UpdateRecurringExpenseRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<RecurringExpenseResponse> result =
            await financialPlanningService.UpdateRecurringExpenseAsync(
                userId,
                id,
                request,
                cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpDelete("recurring-expenses/{id:guid}")]
    [EndpointSummary("Exclui uma despesa recorrente visível ao usuário.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRecurringExpense(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<bool> result =
            await financialPlanningService.DeleteRecurringExpenseAsync(
                userId,
                id,
                cancellationToken);
        return result.Succeeded ? NoContent() : ToActionResult(result.Error);
    }

    [HttpPut("groups/{groupId:guid}/financial-settings")]
    [EndpointSummary("Atualiza o saldo inicial e sua data de referência.")]
    [ProducesResponseType(typeof(FinancialSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateFinancialSettings(
        Guid groupId,
        UpdateFinancialSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<FinancialSettingsResponse> result =
            await financialPlanningService.UpdateFinancialSettingsAsync(
                userId,
                groupId,
                request,
                cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    [HttpGet("financial-projection/{groupId:guid}")]
    [EndpointSummary("Calcula uma estimativa financeira mensal do grupo.")]
    [ProducesResponseType(typeof(FinancialProjectionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFinancialProjection(
        Guid groupId,
        [FromQuery] int months = FinancialProjectionCalculator.DefaultMonths,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out Guid userId))
        {
            return Unauthorized();
        }

        FinancialOperationResult<FinancialProjectionResponse> result =
            await financialPlanningService.GetProjectionAsync(
                userId,
                groupId,
                months,
                cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToActionResult(result.Error);
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private IActionResult ToActionResult(FinancialOperationError? error) =>
        error switch
        {
            FinancialOperationError.NotFound => NotFound(),
            FinancialOperationError.InvalidCategory => Problem(statusCode: 400, title: "A categoria deve pertencer ao grupo e ao tipo de lançamento."),
            FinancialOperationError.InvalidOwner => Problem(statusCode: 400, title: "O titular é inválido para este lançamento."),
            FinancialOperationError.InvalidAllocations => Problem(statusCode: 400, title: "Informe todos os membros uma vez e distribua exatamente o saldo inicial entre eles e a parcela compartilhada."),
            FinancialOperationError.SettledSchedule => Problem(statusCode: 409, title: "A agenda não pode ser alterada após registrar uma ocorrência."),
            FinancialOperationError.DuplicateOccurrence or
                FinancialOperationError.IncomeHasRealizations => Conflict(new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = error == FinancialOperationError.DuplicateOccurrence
                        ? "O recebimento desta ocorrência já foi registrado."
                        : "A receita possui recebimentos realizados e não pode ser excluída."
                }),
            FinancialOperationError.InvalidProjectionPeriod => BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "O período da projeção deve ser de 3, 6 ou 12 meses."
            }),
            FinancialOperationError.InvalidDate => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["initialBalanceDate"] = ["A data de referência não pode estar no futuro."]
                })),
            FinancialOperationError.InvalidRecurrence => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["recurrencePeriod"] = ["O período de recorrência é inválido."]
                })),
            FinancialOperationError.InvalidOccurrenceDate => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["occurrenceDate"] =
                    [
                        "A ocorrência não corresponde à recorrência ou a data de recebimento está no futuro."
                    ]
                })),
            _ => throw new InvalidOperationException(
                "The financial operation failed without an error.")
        };
}
