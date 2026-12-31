using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class ReportsTests
{
    private static Ledger Sample()
    {
        var ledger = new Ledger();
        var ahmed = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, new DateOnly(2026, 11, 5));
        var fatima = ledger.AddCustomer("Fatima Bibi", "0321-7654321", 0, new DateOnly(2026, 12, 2));
        var bilal = ledger.AddCustomer("Bilal Hussain", "0333-5550199", 0, new DateOnly(2026, 12, 10));

        // November activity must not leak into the December report.
        ledger.AddCreditSale(ahmed.Id, 9000, new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 20), "");
        ledger.RecordPayment(ahmed.Id, 9000, new DateOnly(2026, 11, 28), PaymentMethod.Cash, "");

        ledger.AddCreditSale(ahmed.Id, 8500, new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 20), "");
        ledger.AddCreditSale(fatima.Id, 6700, new DateOnly(2026, 12, 4), new DateOnly(2027, 1, 3), "");
        ledger.AddCreditSale(bilal.Id, 1800, new DateOnly(2026, 12, 12), new DateOnly(2027, 1, 11), "");
        ledger.RecordPayment(ahmed.Id, 3000, new DateOnly(2026, 12, 15), PaymentMethod.JazzCash, "");
        ledger.RecordPayment(fatima.Id, 2000, new DateOnly(2026, 12, 16), PaymentMethod.Cash, "");
        ledger.RecordPayment(bilal.Id, 2500, new DateOnly(2026, 12, 17), PaymentMethod.Easypaisa, "");
        return ledger;
    }

    [Fact]
    public void Monthly_CountsOnlyThatMonth()
    {
        var report = Reports.Monthly(Sample(), 2026, 12);
        Assert.Equal(17000m, report.CreditGiven);
        Assert.Equal(7500m, report.Collected);
        Assert.Equal(9500m, report.NetChange);
        Assert.Equal(3, report.CreditSales);
        Assert.Equal(3, report.Payments);
        Assert.Equal(2, report.NewCustomers);
    }

    [Fact]
    public void Monthly_SplitsCollectedByMethod()
    {
        var report = Reports.Monthly(Sample(), 2026, 12);
        Assert.Equal(3000m, report.CollectedByMethod[PaymentMethod.JazzCash]);
        Assert.Equal(2000m, report.CollectedByMethod[PaymentMethod.Cash]);
        Assert.Equal(2500m, report.CollectedByMethod[PaymentMethod.Easypaisa]);
        Assert.False(report.CollectedByMethod.ContainsKey(PaymentMethod.Bank));
    }

    [Fact]
    public void Monthly_EmptyMonthIsAllZeros()
    {
        var report = Reports.Monthly(Sample(), 2026, 10);
        Assert.Equal(0m, report.CreditGiven);
        Assert.Equal(0m, report.Collected);
        Assert.Equal(0m, report.NetChange);
        Assert.Empty(report.CollectedByMethod);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Monthly_RejectsBadMonth(int month)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Reports.Monthly(Sample(), 2026, month));
    }

    [Fact]
    public void TopDebtors_LargestBalanceFirstWithOverdueDays()
    {
        var debtors = Reports.TopDebtors(Sample(), 10, new DateOnly(2026, 12, 31));
        // Ahmed 5,500 (due 20 Dec, 11 days overdue), Fatima 4,700, Bilal advance.
        Assert.Equal(2, debtors.Count);
        Assert.Equal("Ahmed Raza", debtors[0].Customer.Name);
        Assert.Equal(5500m, debtors[0].Balance);
        Assert.Equal(11, debtors[0].DaysOverdue);
        Assert.Equal("Fatima Bibi", debtors[1].Customer.Name);
        Assert.Equal(0, debtors[1].DaysOverdue);
    }

    [Fact]
    public void TopDebtors_RespectsCountAndRejectsZero()
    {
        Assert.Single(Reports.TopDebtors(Sample(), 1, new DateOnly(2026, 12, 31)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Reports.TopDebtors(Sample(), 0, new DateOnly(2026, 12, 31)));
    }
}
