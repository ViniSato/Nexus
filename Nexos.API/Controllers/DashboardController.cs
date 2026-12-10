using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.Dashboard;
using Nexos.Application.FinancialPlanning;

namespace Nexos.API.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet("{groupId:guid}")]
    [EndpointSummary("Obtém o dashboard compartilhado de um grupo.")]
    [ProducesResponseType(typeof(DashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetForGroup(
        Guid groupId,
        [FromQuery] int months = FinancialProjectionCalculator.DefaultMonths,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out Guid userId))
        {
            return Unauthorized();
        }

        if (months is not (3 or 6 or 12))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "O período do dashboard deve ser de 3, 6 ou 12 meses."
            });
        }

        DashboardResponse? dashboard = await dashboardService.GetForGroupAsync(
            userId,
            groupId,
            months,
            cancellationToken);
        return dashboard is null ? NotFound() : Ok(dashboard);
    }
}
