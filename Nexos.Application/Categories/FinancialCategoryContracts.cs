using System.ComponentModel.DataAnnotations;
using Nexos.Application.FinancialPlanning;
using Nexos.Domain.Enums;

namespace Nexos.Application.Categories;

/// <summary>Categoria financeira disponível em um grupo.</summary>
public sealed record FinancialCategoryResponse(Guid Id, string Name, FinancialCategoryKind Kind, bool IsPredefined);

/// <summary>Dados para cadastrar uma categoria personalizada.</summary>
public sealed record CreateFinancialCategoryRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [EnumDataType(typeof(FinancialCategoryKind))]
    public required FinancialCategoryKind Kind { get; init; }
}

/// <summary>Novo nome de uma categoria personalizada.</summary>
public sealed record UpdateFinancialCategoryRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }
}

public interface IFinancialCategoryService
{
    Task<IReadOnlyList<FinancialCategoryResponse>?> ListAsync(Guid userId, Guid groupId, CancellationToken ct);
    Task<FinancialOperationResult<FinancialCategoryResponse>> CreateAsync(Guid userId, Guid groupId, CreateFinancialCategoryRequest request, CancellationToken ct);
    Task<FinancialOperationResult<FinancialCategoryResponse>> RenameAsync(Guid userId, Guid groupId, Guid id, UpdateFinancialCategoryRequest request, CancellationToken ct);
    Task<FinancialOperationResult<bool>> DeleteAsync(Guid userId, Guid groupId, Guid id, CancellationToken ct);
}
