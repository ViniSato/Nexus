using System.ComponentModel.DataAnnotations;

namespace Nexos.Application.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class PositiveMoneyAmountAttribute : ValidationAttribute
{
    private const decimal MaximumAmount = 9999999999999999.99m;

    public PositiveMoneyAmountAttribute()
        : base("O valor deve ser positivo e ter no máximo duas casas decimais.")
    {
    }

    public override bool IsValid(object? value) =>
        value is decimal amount
        && amount > 0
        && amount <= MaximumAmount
        && decimal.Round(amount, 2) == amount;
}
