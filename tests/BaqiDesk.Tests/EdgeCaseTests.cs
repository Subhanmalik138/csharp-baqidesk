using BaqiDesk.Core;

namespace BaqiDesk.Tests;

/// <summary>Boundary cases a real khata hits: exact-limit sales, paisa
/// amounts, aging bucket edges, leap-year due dates.</summary>
public class EdgeCaseTests
{
    private static readonly DateOnly Day1 = new(2026, 12, 1);

    [Fact]
    public void CreditSale_ExactlyAtLimitIsNotOverLimit()
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 5000, Day1);
        var result = ledger.AddCreditSale(c.Id, 5000, Day1, Day1.AddDays(30), "");
        Assert.False(result.OverLimit);
        var over = ledger.AddCreditSale(c.Id, 0.01m, Day1, Day1.AddDays(30), "");
        Assert.True(over.OverLimit);
    }

    [Fact]
    public void PaisaAmounts_AddUpExactly()
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, Day1);
        ledger.AddCreditSale(c.Id, 100.10m, Day1, null, "");
        ledger.AddCreditSale(c.Id, 200.20m, Day1, null, "");
        ledger.RecordPayment(c.Id, 300.30m, Day1, PaymentMethod.Cash, "");
        Assert.Equal(0m, ledger.Balance(c.Id));
    }

    [Theory]
    [InlineData(0, "current")]
    [InlineData(1, "1-30")]
    [InlineData(30, "1-30")]
    [InlineData(31, "31-60")]
    [InlineData(60, "31-60")]
    [InlineData(61, "61-90")]
    [InlineData(90, "61-90")]
    [InlineData(91, "90+")]
    public void Aging_BucketBoundariesAreExact(int daysPastDue, string bucket)
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, Day1);
        var due = new DateOnly(2026, 12, 31);
        ledger.AddCreditSale(c.Id, 1000, due.AddDays(-30), due, "");

        var aging = ledger.Aging(due.AddDays(daysPastDue));
        var actual = bucket switch
        {
            "current" => aging.Current,
            "1-30" => aging.Days1To30,
            "31-60" => aging.Days31To60,
            "61-90" => aging.Days61To90,
            _ => aging.Over90,
        };
        Assert.Equal(1000m, actual);
        Assert.Equal(1000m, aging.TotalOutstanding);
    }

    [Fact]
    public void Overdue_DueTodayIsNotOverdueYet()
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, Day1);
        ledger.AddCreditSale(c.Id, 1000, Day1, new DateOnly(2026, 12, 31), "");
        Assert.Empty(ledger.Overdue(new DateOnly(2026, 12, 31)));
        Assert.Single(ledger.Overdue(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Statement_SameDayEntriesKeepEntryOrder()
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, Day1);
        ledger.AddCreditSale(c.Id, 500, Day1, null, "first");
        ledger.RecordPayment(c.Id, 500, Day1, PaymentMethod.Cash, "second");
        ledger.AddCreditSale(c.Id, 250, Day1, null, "third");
        var lines = ledger.Statement(c.Id);
        Assert.Equal(new[] { 500m, 0m, 250m }, lines.Select(l => l.RunningBalance).ToArray());
    }

    [Fact]
    public void LeapYearFebruary_DueDateMathHolds()
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, new DateOnly(2028, 2, 1));
        // 2028 is a leap year: 1 Feb + 30 days = 2 Mar.
        ledger.AddCreditSale(c.Id, 1000, new DateOnly(2028, 2, 1),
            new DateOnly(2028, 2, 1).AddDays(30), "");
        var overdue = ledger.Overdue(new DateOnly(2028, 3, 3));
        Assert.Single(overdue);
        Assert.Equal(1, overdue[0].DaysOverdue);
    }
}
