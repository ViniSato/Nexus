using System.Text;
using System.Text.RegularExpressions;
using Nexos.Domain.Enums;

namespace Nexos.Domain.Entities;

public sealed class FinancialCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public FinancialCategoryKind Kind { get; set; }
    public bool IsPredefined { get; set; }

    public string Name
    {
        get;
        set
        {
            field = CleanName(value);
            NormalizedName = field.ToUpperInvariant();
        }
    } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public static string CleanName(string name) =>
        Regex.Replace(name.Normalize(NormalizationForm.FormC).Trim(), @"\s+", " ");

    public static IEnumerable<FinancialCategory> CreatePresets(Guid groupId)
    {
        string[] expenseNames =
        [
            "Alimentação", "Moradia", "Transporte", "Saúde", "Educação", "Lazer", "Compras",
            "Assinaturas e serviços", "Contas e utilidades", "Impostos e taxas", "Viagens", "Outros"
        ];
        string[] incomeNames = ["Salário", "Freelance", "Investimentos", "Rendimentos", "Reembolsos", "Vendas", "Outros"];
        return expenseNames.Select(name => Preset(name, FinancialCategoryKind.Expense))
            .Concat(incomeNames.Select(name => Preset(name, FinancialCategoryKind.Income)));

        FinancialCategory Preset(string name, FinancialCategoryKind kind) =>
            new() { Name = name, GroupId = groupId, Kind = kind, IsPredefined = true };
    }
}
