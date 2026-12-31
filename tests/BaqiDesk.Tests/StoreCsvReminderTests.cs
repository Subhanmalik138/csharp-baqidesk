using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class StoreCsvReminderTests : IDisposable
{
    private static readonly DateOnly Day0 = new(2026, 12, 1);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public StoreCsvReminderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Ledger SampleLedger()
    {
        var ledger = new Ledger();
        var ahmed = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 20000, Day0);
        var fatima = ledger.AddCustomer("Fatima Bibi", "0321-7654321", 10000, Day0);
        ledger.AddCreditSale(ahmed.Id, 8500, Day0, Day0.AddDays(30), "rashan, monthly");
        ledger.RecordPayment(ahmed.Id, 3000, Day0.AddDays(10), PaymentMethod.JazzCash, "part payment");
        ledger.AddCreditSale(fatima.Id, 6700, Day0.AddDays(2), Day0.AddDays(32), "uniform");
        return ledger;
    }

    [Fact]
    public void JsonStore_RoundTripsBalancesAndIds()
    {
        var path = Path.Combine(_dir, "khata.json");
        JsonStore.Save(SampleLedger(), path);
        var loaded = JsonStore.Load(path);
        Assert.Equal(5500m, loaded.Balance(1));
        Assert.Equal(6700m, loaded.Balance(2));
        var next = loaded.AddCustomer("New", "0333-0000000", 0, Day0);
        Assert.Equal(3, next.Id);
    }

    [Fact]
    public void JsonStore_MissingFile_GivesEmptyLedger()
    {
        var loaded = JsonStore.Load(Path.Combine(_dir, "nope.json"));
        Assert.Empty(loaded.Customers);
    }

    [Fact]
    public void JsonStore_DamagedFile_ThrowsAndKeepsFile()
    {
        var path = Path.Combine(_dir, "khata.json");
        File.WriteAllText(path, "{ not json !!!");
        Assert.Throws<InvalidDataException>(() => JsonStore.Load(path));
        Assert.Equal("{ not json !!!", File.ReadAllText(path));
    }

    [Fact]
    public void Csv_ExportImport_RoundTrips()
    {
        var csv = Csv.Export(SampleLedger());
        var restored = new Ledger();
        var count = Csv.Import(restored, csv);
        Assert.Equal(3, count);
        Assert.Equal(5500m, restored.Balance(1));
        Assert.Equal(6700m, restored.Balance(2));
        Assert.Equal("rashan, monthly", restored.Entries[0].Note);
    }

    [Fact]
    public void Csv_ImportIntoNonEmptyLedger_IsRefused()
    {
        var csv = Csv.Export(SampleLedger());
        Assert.Throws<InvalidOperationException>(() => Csv.Import(SampleLedger(), csv));
    }

    [Fact]
    public void Csv_BadLine_ImportsNothing()
    {
        var csv = Csv.Header + "\n1,1,Ahmed,0300,CreditSale,not-a-number,2026-12-01,,,\n";
        var ledger = new Ledger();
        Assert.Throws<InvalidDataException>(() => Csv.Import(ledger, csv));
        Assert.Empty(ledger.Customers);
    }

    [Fact]
    public void Reminder_RomanUrdu_ContainsNameBalanceAndShop()
    {
        var ledger = SampleLedger();
        var message = Reminders.RomanUrdu(ledger, 1, "Malik General Store", Day0.AddDays(45));
        Assert.Contains("Ahmed Raza", message);
        Assert.Contains("Rs 5,500", message);
        Assert.Contains("Malik General Store", message);
    }

    [Fact]
    public void Reminder_ClearAccount_SaysClear()
    {
        var ledger = new Ledger();
        var c = ledger.AddCustomer("Bilal", "0333-5550199", 0, Day0);
        var message = Reminders.English(ledger, c.Id, "Malik General Store", Day0);
        Assert.Contains("fully settled", message);
    }

    [Fact]
    public void Money_FormatsWithThousandsSeparator()
    {
        Assert.Equal("Rs 12,500", Reminders.Money(12500m));
        Assert.Equal("Rs 99.5", Reminders.Money(99.5m));
    }
}
