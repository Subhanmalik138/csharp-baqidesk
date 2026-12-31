using BaqiDesk.Core;

namespace BaqiDesk.Tests;

public class SettingsTests
{
    [Fact]
    public void Defaults_Are30DaysRomanUrduNoShopName()
    {
        var ledger = new Ledger();
        Assert.Equal(30, ledger.Settings.DefaultDueDays);
        Assert.Equal("ur", ledger.Settings.ReminderLanguage);
        Assert.Equal("", ledger.Settings.ShopName);
    }

    [Fact]
    public void UpdateSettings_TrimsNameAndNormalizesLanguage()
    {
        var ledger = new Ledger();
        var saved = ledger.UpdateSettings(new ShopSettings("  Malik Store  ", 15, "EN"));
        Assert.Equal("Malik Store", saved.ShopName);
        Assert.Equal("en", saved.ReminderLanguage);
        Assert.Equal(15, ledger.Settings.DefaultDueDays);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    [InlineData(-5)]
    public void UpdateSettings_RejectsDueDaysOutside1To365(int days)
    {
        var ledger = new Ledger();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ledger.UpdateSettings(new ShopSettings("Shop", days, "ur")));
    }

    [Fact]
    public void UpdateSettings_RejectsUnknownLanguage()
    {
        var ledger = new Ledger();
        Assert.Throws<ArgumentException>(() =>
            ledger.UpdateSettings(new ShopSettings("Shop", 30, "fr")));
    }

    [Fact]
    public void Settings_SurviveSaveAndLoad()
    {
        var path = Path.Combine(Path.GetTempPath(), $"baqidesk-{Guid.NewGuid():N}.json");
        try
        {
            var ledger = new Ledger();
            ledger.UpdateSettings(new ShopSettings("Malik General Store", 45, "en"));
            ledger.AddCustomer("Ahmed Raza", "0300-1234567", 0, new DateOnly(2026, 12, 1));
            JsonStore.Save(ledger, path);

            var loaded = JsonStore.Load(path);
            Assert.Equal("Malik General Store", loaded.Settings.ShopName);
            Assert.Equal(45, loaded.Settings.DefaultDueDays);
            Assert.Equal("en", loaded.Settings.ReminderLanguage);
            Assert.Single(loaded.Customers);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void Version1File_LoadsWithDefaultSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"baqidesk-{Guid.NewGuid():N}.json");
        try
        {
            // A khata written by the first release: no Settings field.
            File.WriteAllText(path, """
                {
                  "Version": 1,
                  "Customers": [
                    { "Id": 1, "Name": "Ahmed Raza", "Phone": "0300-1234567",
                      "CreditLimit": 20000, "OpenedOn": "2026-11-01" }
                  ],
                  "Entries": []
                }
                """);
            var loaded = JsonStore.Load(path);
            Assert.Single(loaded.Customers);
            Assert.Equal(ShopSettings.Default, loaded.Settings);

            // Next save upgrades the file to version 2.
            JsonStore.Save(loaded, path);
            Assert.Contains("\"Version\": 2", File.ReadAllText(path));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
