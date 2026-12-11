using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.FinancialPlanning;

namespace Nexos.API.Controllers;

[ApiController]
[Authorize]
[Route("api/groups/{groupId:guid}/financial-report")]
public sealed class FinancialReportsController(IFinancialReportService reports) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Consulta o caixa ou simula a projeção do grupo sem alterar lançamentos.")]
    [ProducesResponseType(typeof(FinancialReport), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid groupId, FinancialReportRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
            return Unauthorized();
        var result = await reports.GetAsync(userId, groupId, request, cancellationToken);
        return result.Error switch
        {
            null => Ok(result.Value),
            FinancialOperationError.NotFound => NotFound(),
            FinancialOperationError.InvalidReportFilter => Problem(statusCode: 400,
                title: "Confira o período, a categoria e a seleção de membros do grupo."),
            _ => throw new InvalidOperationException("Erro de relatório desconhecido.")
        };
    }
}
