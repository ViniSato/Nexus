using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class FinancialBalanceAttribute : ValidationAttribute
{
    private const decimal MaximumAmount = 9999999999999999.99m;

    public FinancialBalanceAttribute()
        : base("O saldo deve ser compatível com numeric(18,2).")
    {
    }

    public override bool IsValid(object? value) => value is decimal amount && IsValidAmount(amount);

    public static bool IsValidAmount(decimal amount) =>
        amount >= -MaximumAmount
        && amount <= MaximumAmount
        && decimal.Round(amount, 2) == amount;
}
