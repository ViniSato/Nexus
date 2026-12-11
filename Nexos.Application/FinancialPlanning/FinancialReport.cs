using System.ComponentModel.DataAnnotations;
using Nexos.Domain.Enums;

namespace Nexos.Application.FinancialPlanning;

public enum MemberScope { All, Selected, Shared }

/// <summary>Filtros de caixa e hipóteses não persistidas da projeção.</summary>
public sealed record FinancialReportRequest
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    [EnumDataType(typeof(MemberScope))]
    public MemberScope Scope { get; init; }
    [Required]
    public Guid[] MemberIds { get; init; } = [];
    public Guid? CategoryId { get; init; }
    public bool Projection { get; init; }
    public int Months { get; init; } = 6;
    [Range(-100, 1000)]
    public decimal IncomeChangePercent { get; init; }
    [Range(-100, 1000)]
    public decimal ExpenseChangePercent { get; init; }
}

public sealed record ReportMember(Guid UserId, string Name, decimal OpeningBalance);
public sealed record ReportCategory(Guid Id, string Name, FinancialCategoryKind Kind);
public sealed record CashMovement(Guid Id, DateOnly Date, FinancialCategoryKind Kind, string Description,
    Guid CategoryId, Guid? OwnerUserId, decimal Amount, bool Realized = true);
public sealed record CashPeriod(DateOnly Month, decimal Income, decimal Expense, decimal Balance);
public sealed record MemberTotal(Guid? UserId, string Name, decimal Income, decimal Expense, decimal Balance);
public sealed record CategoryTotal(Guid Id, decimal Total);

/// <summary>Movimentações efetivas e saldos reconciliados para uma seleção.</summary>
public sealed record CashReport(DateOnly From, DateOnly To, decimal StartingBalance,
    decimal Balance, decimal Income, decimal Expense, IReadOnlyList<CashMovement> Movements,
    IReadOnlyList<CashPeriod> Evolution, IReadOnlyList<MemberTotal> Comparison,
    IReadOnlyList<CategoryTotal> Distribution);

/// <summary>Resultado calculado para a tela ativa, junto com as opções de filtro do grupo.</summary>
public sealed record FinancialReport(string GroupName, ReportMember[] Members, ReportCategory[] Categories,
    CashReport? Cash, FinancialProjectionResponse? Projection, decimal[] Baseline);

public interface IFinancialReportService
{
    Task<FinancialOperationResult<FinancialReport>> GetAsync(Guid userId, Guid groupId,
        FinancialReportRequest request, CancellationToken cancellationToken);
}
