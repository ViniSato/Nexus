using System.Globalization;
using Nexos.Application.Validation;

namespace Nexos.Tests;

public sealed class PositiveMoneyAmountAttributeTests
{
    [Theory]
    [InlineData("0", false)]
    [InlineData("-0.01", false)]
    [InlineData("0.001", false)]
    [InlineData("1.234", false)]
    [InlineData("0.01", true)]
    [InlineData("9999999999999999.99", true)]
    [InlineData("10000000000000000", false)]
    public void IsValid_EnforcesPositiveAmountAndDatabasePrecision(string input, bool expected)
    {
        decimal amount = decimal.Parse(input, CultureInfo.InvariantCulture);

        Assert.Equal(expected, new PositiveMoneyAmountAttribute().IsValid(amount));
    }
}
