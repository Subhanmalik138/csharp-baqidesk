using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class LedgerTests
{
    private static readonly DateOnly Day0 = new(2026, 12, 1);

    private static Ledger LedgerWithCustomer(decimal limit = 0)
    {
        var ledger = new Ledger();
        ledger.AddCustomer("Ahmed Raza", "0300-1234567", limit, Day0);
        return ledger;
    }

    [Fact]
    public void CreditSale_IncreasesBalance()
    {
        var ledger = LedgerWithCustomer();
        var result = ledger.AddCreditSale(1, 5000, Day0, Day0.AddDays(30), "rashan");
        Assert.Equal(5000m, result.NewBalance);
        Assert.Equal(5000m, ledger.Balance(1));
    }

    [Fact]
    public void PartialPayment_ReducesBalance()
    {
        var ledger = LedgerWithCustomer();
        ledger.AddCreditSale(1, 5000, Day0, Day0.AddDays(30), "");
        ledger.RecordPayment(1, 2000, Day0.AddDays(5), PaymentMethod.Cash, "");
        Assert.Equal(3000m, ledger.Balance(1));
    }

    [Fact]
    public void Overpayment_BecomesAdvance()
    {
        var ledger = LedgerWithCustomer();
        ledger.AddCreditSale(1, 1800, Day0, Day0.AddDays(30), "");
        ledger.RecordPayment(1, 2500, Day0.AddDays(1), PaymentMethod.Easypaisa, "");
        Assert.Equal(-700m, ledger.Balance(1));
    }

    [Fact]
    public void DuplicatePhone_IsRejected_EvenWithDifferentFormatting()
    {
        var ledger = LedgerWithCustomer();
        Assert.Throws<InvalidOperationException>(() =>
            ledger.AddCustomer("Ahmed (doosra)", "0300 1234567", 0, Day0));
    }

    [Fact]
    public void SameNameDifferentPhone_IsAllowed()
    {
        var ledger = LedgerWithCustomer();
        var second = ledger.AddCustomer("Ahmed Raza", "0321-9999999", 0, Day0);
        Assert.Equal(2, second.Id);
    }

    [Fact]
    public void CreditLimit_CrossingIsFlaggedButRecorded()
    {
        var ledger = LedgerWithCustomer(limit: 10000);
        var first = ledger.AddCreditSale(1, 8000, Day0, null, "");
        var second = ledger.AddCreditSale(1, 3000, Day0, null, "");
        Assert.False(first.OverLimit);
        Assert.True(second.OverLimit);
        Assert.Equal(11000m, ledger.Balance(1));
    }

    [Fact]
    public void ZeroLimit_MeansNoLimit()
    {
        var ledger = LedgerWithCustomer(limit: 0);
        var result = ledger.AddCreditSale(1, 999999, Day0, null, "");
        Assert.False(result.OverLimit);
    }

    [Fact]
    public void NonPositiveOrSubPaisaAmounts_AreRejected()
    {
        var ledger = LedgerWithCustomer();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ledger.AddCreditSale(1, 0, Day0, null, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ledger.RecordPayment(1, -500, Day0, PaymentMethod.Cash, ""));
        Assert.Throws<ArgumentException>(() =>
            ledger.AddCreditSale(1, 100.001m, Day0, null, ""));
    }

    [Fact]
    public void UnknownCustomer_Throws()
    {
        var ledger = LedgerWithCustomer();
        Assert.Throws<KeyNotFoundException>(() => ledger.Balance(99));
        Assert.Throws<KeyNotFoundException>(() =>
            ledger.AddCreditSale(99, 100, Day0, null, ""));
    }

    [Fact]
    public void Statement_RunningBalanceInDateOrder()
    {
        var ledger = LedgerWithCustomer();
        ledger.AddCreditSale(1, 5000, Day0.AddDays(2), null, "second");
        ledger.AddCreditSale(1, 1000, Day0, null, "first");
        ledger.RecordPayment(1, 1500, Day0.AddDays(3), PaymentMethod.Cash, "");
        var lines = ledger.Statement(1);
        Assert.Equal(new[] { 1000m, 6000m, 4500m },
            lines.Select(l => l.RunningBalance).ToArray());
    }

    [Fact]
    public void UnpaidCredit_PaymentClearsOldestFirst()
    {
        var ledger = LedgerWithCustomer();
        ledger.AddCreditSale(1, 5000, Day0, Day0.AddDays(10), "old");
        ledger.AddCreditSale(1, 3000, Day0.AddDays(20), Day0.AddDays(50), "new");
        ledger.RecordPayment(1, 6000, Day0.AddDays(25), PaymentMethod.Cash, "");
        var unpaid = ledger.UnpaidCredit(1);
        Assert.Single(unpaid);
        Assert.Equal("new", unpaid[0].Credit.Note);
        Assert.Equal(2000m, unpaid[0].Unpaid);
    }

    [Fact]
    public void Aging_BucketsByDaysPastDue()
    {
        var ledger = new Ledger();
        var asOf = new DateOnly(2026, 12, 31);
        (int dueDaysAgo, decimal amount)[] cases =
            { (-5, 100), (10, 200), (45, 300), (75, 400), (120, 500) };
        var i = 0;
        foreach (var (dueDaysAgo, amount) in cases)
        {
            var c = ledger.AddCustomer($"Customer {++i}", $"030{i}-0000000", 0, Day0);
            ledger.AddCreditSale(c.Id, amount, asOf.AddDays(-dueDaysAgo - 30),
                asOf.AddDays(-dueDaysAgo), "");
        }
        var aging = ledger.Aging(asOf);
        Assert.Equal(100m, aging.Current);
        Assert.Equal(200m, aging.Days1To30);
        Assert.Equal(300m, aging.Days31To60);
        Assert.Equal(400m, aging.Days61To90);
        Assert.Equal(500m, aging.Over90);
        Assert.Equal(1500m, aging.TotalOutstanding);
        Assert.Equal(1400m, aging.TotalOverdue);
    }

    [Fact]
    public void Overdue_OnlyPastDueUnpaid_SortedOldestFirst()
    {
        var ledger = new Ledger();
        var asOf = new DateOnly(2026, 12, 31);
        var a = ledger.AddCustomer("A", "0300-1111111", 0, Day0);
        var b = ledger.AddCustomer("B", "0300-2222222", 0, Day0);
        var c = ledger.AddCustomer("C", "0300-3333333", 0, Day0);
        ledger.AddCreditSale(a.Id, 1000, Day0, asOf.AddDays(-5), "");
        ledger.AddCreditSale(b.Id, 2000, Day0, asOf.AddDays(-40), "");
        ledger.AddCreditSale(c.Id, 3000, Day0, asOf.AddDays(10), ""); // not due yet
        var overdue = ledger.Overdue(asOf);
        Assert.Equal(2, overdue.Count);
        Assert.Equal(b.Id, overdue[0].Customer.Id);
        Assert.Equal(40, overdue[0].DaysOverdue);
    }

    [Fact]
    public void Summary_CountsAndCollections()
    {
        var ledger = new Ledger();
        var asOf = new DateOnly(2026, 12, 31);
        var a = ledger.AddCustomer("A", "0300-1111111", 0, Day0);
        var b = ledger.AddCustomer("B", "0300-2222222", 0, Day0);
        ledger.AddCreditSale(a.Id, 4000, Day0, asOf.AddDays(-1), "");
        ledger.RecordPayment(a.Id, 1500, new DateOnly(2026, 12, 15), PaymentMethod.Cash, "");
        ledger.RecordPayment(b.Id, 700, new DateOnly(2026, 12, 20), PaymentMethod.JazzCash, "");
        var summary = ledger.Summary(asOf);
        Assert.Equal(2, summary.Customers);
        Assert.Equal(1, summary.CustomersOwing);
        Assert.Equal(2500m, summary.TotalOutstanding);
        Assert.Equal(700m, summary.AdvanceHeld);
        Assert.Equal(2200m, summary.CollectedThisMonth);
    }

    [Fact]
    public void Search_ByNameAndPhoneDigits()
    {
        var ledger = LedgerWithCustomer();
        ledger.AddCustomer("Fatima Bibi", "0321-7654321", 0, Day0);
        Assert.Single(ledger.SearchCustomers("fatima"));
        Assert.Single(ledger.SearchCustomers("7654321"));
        Assert.Equal(2, ledger.SearchCustomers("").Count);
    }
}
