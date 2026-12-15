using SMS.Domain.ValueObjects;
using Xunit;

namespace SMS.UnitTests.Domain;

public class MoneyTests
{
    [Fact]
    public void Constructor_WithValidAmountAndCurrency_CreatesInstanceWithTwoDecimals()
    {
        var money = new Money(1234.567m, "USD");

        Assert.Equal(1234.57m, money.Amount);
        Assert.Equal("USD", money.Currency);
    }

    [Fact]
    public void Zero_FactoryMethod_ReturnsZeroAmount()
    {
        var zeroUsd = Money.Zero("USD");

        Assert.Equal(0.00m, zeroUsd.Amount);
        Assert.Equal("USD", zeroUsd.Currency);
        Assert.True(zeroUsd.IsZero);
    }

    [Fact]
    public void Add_SameCurrency_ReturnsCorrectSum()
    {
        var m1 = new Money(150.25m, "USD");
        var m2 = new Money(49.75m, "USD");

        var sum = m1 + m2;

        Assert.Equal(200.00m, sum.Amount);
        Assert.Equal("USD", sum.Currency);
    }

    [Fact]
    public void Add_DifferentCurrencies_ThrowsInvalidOperationException()
    {
        var usd = new Money(100.00m, "USD");
        var eur = new Money(100.00m, "EUR");

        Assert.Throws<InvalidOperationException>(() => usd + eur);
    }

    [Fact]
    public void Subtract_SameCurrency_ReturnsCorrectDifference()
    {
        var m1 = new Money(500.00m, "USD");
        var m2 = new Money(125.50m, "USD");

        var diff = m1 - m2;

        Assert.Equal(374.50m, diff.Amount);
        Assert.Equal("USD", diff.Currency);
    }

    [Fact]
    public void Multiply_ByFactor_ReturnsCorrectProduct()
    {
        var m = new Money(150.00m, "USD");

        var product = m * 3m;

        Assert.Equal(450.00m, product.Amount);
        Assert.Equal("USD", product.Currency);
    }

    [Fact]
    public void Comparisons_SameCurrency_WorkCorrectly()
    {
        var small = new Money(50.00m, "USD");
        var big = new Money(100.00m, "USD");

        Assert.True(small < big);
        Assert.True(big > small);
        Assert.True(small <= big);
        Assert.True(big >= small);
        Assert.False(small > big);
    }

    [Fact]
    public void Equality_SameAmountAndCurrency_AreEqual()
    {
        var m1 = new Money(250.00m, "USD");
        var m2 = new Money(250.00m, "USD");

        Assert.Equal(m1, m2);
        Assert.True(m1 == m2);
    }
}
