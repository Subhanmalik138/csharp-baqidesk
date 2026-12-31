using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class StatementTextTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);

    [Fact]
    public void RenderText_ShowsTotalsBalanceAndOverdueNote()
    {
        var ledger = new Ledger();
        var ahmed = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, Today.AddDays(-60));
        ledger.AddCreditSale(ahmed.Id, 8500, Today.AddDays(-40), Today.AddDays(-10), "rashan");
        ledger.RecordPayment(ahmed.Id, 3000, Today.AddDays(-5), PaymentMethod.Cash, "");

        var text = Statements.RenderText(ledger, ahmed.Id, "Malik General Store", Today);
        Assert.Contains("Malik General Store", text);
        Assert.Contains("Ahmed Raza (0300-1234567)", text);
        Assert.Contains("Total udhaar: Rs 8,500", text);
        Assert.Contains("Total paid:   Rs 3,000", text);
        Assert.Contains("Baqi (still owed): Rs 5,500", text);
        Assert.Contains("10 days overdue", text);
    }

    [Fact]
    public void RenderText_ClearAndAdvanceWording()
    {
        var ledger = new Ledger();
        var fatima = ledger.AddCustomer("Fatima Bibi", "0321-7654321", 0, Today.AddDays(-10));
        ledger.AddCreditSale(fatima.Id, 1000, Today.AddDays(-5), Today.AddDays(25), "");
        ledger.RecordPayment(fatima.Id, 1000, Today.AddDays(-1), PaymentMethod.Bank, "");
        Assert.Contains("Hisaab clear",
            Statements.RenderText(ledger, fatima.Id, "", Today));

        ledger.RecordPayment(fatima.Id, 500, Today, PaymentMethod.Cash, "advance");
        Assert.Contains("Advance held: Rs 500",
            Statements.RenderText(ledger, fatima.Id, "", Today));
    }

    [Fact]
    public void RenderText_EmptyKhataIsHonest()
    {
        var ledger = new Ledger();
        var bilal = ledger.AddCustomer("Bilal Hussain", "0333-5550199", 0, Today);
        var text = Statements.RenderText(ledger, bilal.Id, "", Today);
        Assert.Contains("(no entries yet)", text);
        Assert.Contains("Hisaab clear", text);
    }
}
