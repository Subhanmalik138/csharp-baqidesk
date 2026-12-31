using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class DueSoonTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);

    private static Ledger Sample()
    {
        var ledger = new Ledger();
        var ahmed = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, Today.AddDays(-60));
        var fatima = ledger.AddCustomer("Fatima Bibi", "0321-7654321", 0, Today.AddDays(-40));
        var bilal = ledger.AddCustomer("Bilal Hussain", "0333-5550199", 0, Today.AddDays(-20));

        // Due in 3 days, partly paid: only the unpaid part is due soon.
        ledger.AddCreditSale(ahmed.Id, 8500, Today.AddDays(-27), Today.AddDays(3), "rashan");
        ledger.RecordPayment(ahmed.Id, 3000, Today.AddDays(-5), PaymentMethod.Cash, "");
        // Already overdue: belongs to the overdue list, not due-soon.
        ledger.AddCreditSale(fatima.Id, 6700, Today.AddDays(-35), Today.AddDays(-5), "uniform");
        // Due today: inside the window.
        ledger.AddCreditSale(bilal.Id, 1800, Today.AddDays(-10), Today, "accessories");
        return ledger;
    }

    [Fact]
    public void DueSoon_ShowsUnpaidPartDueInWindow_SoonestFirst()
    {
        var due = Reports.DueSoon(Sample(), Today, 7);
        Assert.Equal(2, due.Count);
        Assert.Equal("Bilal Hussain", due[0].Customer.Name);
        Assert.Equal(0, due[0].DaysUntilDue);
        Assert.Equal(1800m, due[0].AmountDueInWindow);
        Assert.Equal("Ahmed Raza", due[1].Customer.Name);
        Assert.Equal(3, due[1].DaysUntilDue);
        Assert.Equal(5500m, due[1].AmountDueInWindow);
        Assert.Equal(5500m, due[1].Balance);
    }

    [Fact]
    public void DueSoon_WindowBoundaryIsInclusive()
    {
        Assert.Single(Reports.DueSoon(Sample(), Today, 0));
        Assert.Equal(2, Reports.DueSoon(Sample(), Today, 3).Count);
    }

    [Fact]
    public void DueSoon_NegativeWindowThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Reports.DueSoon(Sample(), Today, -1));
    }
}
