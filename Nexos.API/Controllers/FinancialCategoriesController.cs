using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexos.Application.Categories;
using Nexos.Application.FinancialPlanning;

namespace Nexos.API.Controllers;

[ApiController, Authorize]
[Route("api/groups/{groupId:guid}/categories")]
public sealed class FinancialCategoriesController(IFinancialCategoryService service) : ControllerBase
{
    [HttpGet, EndpointSummary("Lista as categorias de receitas e despesas do grupo.")]
    public async Task<ActionResult<IReadOnlyList<FinancialCategoryResponse>>> List(Guid groupId, CancellationToken ct)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        var list = await service.ListAsync(userId, groupId, ct);
        return list is null ? NotFound() : Ok(list);
    }

    [HttpPost, EndpointSummary("Cria uma categoria personalizada no grupo.")]
    [ProducesResponseType(typeof(FinancialCategoryResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid groupId, CreateFinancialCategoryRequest request, CancellationToken ct)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        var result = await service.CreateAsync(userId, groupId, request, ct);
        return result.Succeeded ? Created($"{Request.Path}/{result.Value!.Id}", result.Value) : Error(result.Error);
    }

    [HttpPut("{categoryId:guid}"), EndpointSummary("Renomeia uma categoria personalizada.")]
    [ProducesResponseType(typeof(FinancialCategoryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Rename(Guid groupId, Guid categoryId, UpdateFinancialCategoryRequest request, CancellationToken ct)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        var result = await service.RenameAsync(userId, groupId, categoryId, request, ct);
        return result.Succeeded ? Ok(result.Value) : Error(result.Error);
    }

    [HttpDelete("{categoryId:guid}"), EndpointSummary("Remove uma categoria personalizada sem lançamentos.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid groupId, Guid categoryId, CancellationToken ct)
    {
        if (!TryUser(out var userId)) return Unauthorized();
        var result = await service.DeleteAsync(userId, groupId, categoryId, ct);
        return result.Succeeded ? NoContent() : Error(result.Error);
    }

    private bool TryUser(out Guid userId) => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    private IActionResult Error(FinancialOperationError? error) => error switch
    {
        FinancialOperationError.NotFound => NotFound(),
        FinancialOperationError.DuplicateCategory => Problem(statusCode: 409, title: "Já existe uma categoria com esse nome para esse tipo."),
        FinancialOperationError.PredefinedCategory => Problem(statusCode: 409, title: "As categorias predefinidas não podem ser alteradas."),
        FinancialOperationError.CategoryInUse => Problem(statusCode: 409, title: "A categoria está em uso e não pode ser excluída."),
        _ => throw new InvalidOperationException("Unexpected category operation result.")
    };
}
