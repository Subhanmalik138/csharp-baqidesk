using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class AuditBackupTests
{
    private static string TempPath() =>
        Path.Combine(Path.GetTempPath(), $"baqidesk-{Guid.NewGuid():N}.json");

    [Fact]
    public void Check_HealthyKhataHasNoIssues()
    {
        var ledger = new Ledger();
        var ahmed = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 20000, new DateOnly(2026, 12, 1));
        ledger.AddCreditSale(ahmed.Id, 8500, new DateOnly(2026, 12, 2), new DateOnly(2027, 1, 1), "");
        ledger.RecordPayment(ahmed.Id, 3000, new DateOnly(2026, 12, 10), PaymentMethod.Cash, "");
        Assert.Empty(Audit.Check(ledger));
    }

    [Fact]
    public void Check_FlagsHandEditedDamage()
    {
        var path = TempPath();
        try
        {
            // Duplicate phone, orphan entry, negative amount, payment
            // without a method, due date before the entry date.
            File.WriteAllText(path, """
                {
                  "Version": 2,
                  "Customers": [
                    { "Id": 1, "Name": "Ahmed Raza", "Phone": "0300-1234567",
                      "CreditLimit": 0, "OpenedOn": "2026-12-01" },
                    { "Id": 2, "Name": "Ahmed Raza 2", "Phone": "03001234567",
                      "CreditLimit": 0, "OpenedOn": "2026-12-01" }
                  ],
                  "Entries": [
                    { "Id": 1, "CustomerId": 99, "Kind": "CreditSale", "Amount": -500,
                      "Date": "2026-12-02", "DueDate": "2026-12-01", "Method": null, "Note": "" },
                    { "Id": 2, "CustomerId": 1, "Kind": "Payment", "Amount": 100,
                      "Date": "2026-12-03", "DueDate": null, "Method": null, "Note": "" }
                  ],
                  "Settings": { "ShopName": "", "DefaultDueDays": 30, "ReminderLanguage": "ur" }
                }
                """);
            var issues = Audit.Check(JsonStore.Load(path));
            Assert.Contains(issues, i => i.Contains("share phone"));
            Assert.Contains(issues, i => i.Contains("missing customer"));
            Assert.Contains(issues, i => i.Contains("non-positive"));
            Assert.Contains(issues, i => i.Contains("no payment method"));
            Assert.Contains(issues, i => i.Contains("before its own date"));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Backup_CopiesAndRefusesToOverwrite()
    {
        var path = TempPath();
        var backup = TempPath();
        try
        {
            var ledger = new Ledger();
            ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, new DateOnly(2026, 12, 1));
            JsonStore.Save(ledger, path);

            var saved = JsonStore.Backup(path, backup);
            Assert.Equal(backup, saved);
            Assert.Single(JsonStore.Load(backup).Customers);
            Assert.Throws<IOException>(() => JsonStore.Backup(path, backup));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(backup)) File.Delete(backup);
        }
    }

    [Fact]
    public void Backup_MissingKhataThrows()
    {
        Assert.Throws<FileNotFoundException>(() => JsonStore.Backup(TempPath()));
    }
}
