using System.Globalization;
using System.Text.Json;
using BaqiDesk.Core;

// BaqiDesk CLI — offline udhaar/khata tracker for small shops.
// Exit codes: 0 ok, 1 usage error, 2 data error (bad id, damaged file...).

var argsList = args.ToList();
string dbPath = "baqidesk.json";
var json = false;
for (var i = argsList.Count - 1; i >= 0; i--)
{
    if (argsList[i] == "--json")
    {
        json = true;
        argsList.RemoveAt(i);
    }
    else if (argsList[i] == "--db" && i + 1 < argsList.Count)
    {
        dbPath = argsList[i + 1];
        argsList.RemoveRange(i, 2);
    }
}

if (argsList.Count == 0 || argsList[0] is "help" or "--help" or "-h")
{
    PrintHelp();
    return argsList.Count == 0 ? 1 : 0;
}

if (argsList[0] is "version" or "--version" or "-v")
{
    Console.WriteLine(json
        ? "{\"name\":\"baqidesk\",\"version\":\"1.0.0\"}"
        : "baqidesk 1.0.0");
    return 0;
}

var command = argsList[0];
var rest = argsList.Skip(1).ToList();
var today = DateOnly.FromDateTime(DateTime.Now);

try
{
    switch (command)
    {
        case "demo":
            return Demo(today, json);
        case "add-customer":
        {
            // add-customer "Name" phone [credit-limit]
            Need(rest, 2, "add-customer \"Name\" phone [credit-limit]");
            var ledger = JsonStore.Load(dbPath);
            var limit = rest.Count > 2 ? ParseMoney(rest[2]) : 0m;
            var customer = ledger.AddCustomer(rest[0], rest[1], limit, today);
            JsonStore.Save(ledger, dbPath);
            Print(json, customer, $"Customer #{customer.Id} added: {customer.Name} ({customer.Phone})" +
                (limit > 0 ? $", credit limit {Reminders.Money(limit)}" : ""));
            return 0;
        }
        case "credit":
        {
            // credit <customer-id> <amount> [due-days] [note...]
            Need(rest, 2, "credit <customer-id> <amount> [due-in-days] [note...]");
            var ledger = JsonStore.Load(dbPath);
            var id = ParseId(rest[0]);
            var amount = ParseMoney(rest[1]);
            var dueDays = ledger.Settings.DefaultDueDays;
            var noteStart = 2;
            if (rest.Count > 2 && int.TryParse(rest[2], out var parsed))
            {
                dueDays = parsed;
                noteStart = 3;
            }
            var note = string.Join(" ", rest.Skip(noteStart));
            var result = ledger.AddCreditSale(id, amount, today, today.AddDays(dueDays), note);
            JsonStore.Save(ledger, dbPath);
            var customer = ledger.GetCustomer(id);
            var text = $"Udhaar recorded: {customer.Name} +{Reminders.Money(amount)}" +
                       $" → balance {Reminders.Money(result.NewBalance)}, due {today.AddDays(dueDays):dd MMM yyyy}";
            if (result.OverLimit)
                text += $"\nWARNING: balance is over the credit limit of {Reminders.Money(customer.CreditLimit)}.";
            Print(json, result, text);
            return 0;
        }
        case "pay":
        {
            // pay <customer-id> <amount> [cash|jazzcash|easypaisa|bank] [note...]
            Need(rest, 2, "pay <customer-id> <amount> [cash|jazzcash|easypaisa|bank] [note...]");
            var ledger = JsonStore.Load(dbPath);
            var id = ParseId(rest[0]);
            var amount = ParseMoney(rest[1]);
            var method = PaymentMethod.Cash;
            var noteStart = 2;
            if (rest.Count > 2 && Enum.TryParse<PaymentMethod>(rest[2], ignoreCase: true, out var parsed))
            {
                method = parsed;
                noteStart = 3;
            }
            var note = string.Join(" ", rest.Skip(noteStart));
            ledger.RecordPayment(id, amount, today, method, note);
            JsonStore.Save(ledger, dbPath);
            var customer = ledger.GetCustomer(id);
            var balance = ledger.Balance(id);
            var text = balance switch
            {
                > 0 => $"Payment recorded: {customer.Name} paid {Reminders.Money(amount)} ({method})" +
                       $" → baqi {Reminders.Money(balance)}",
                0 => $"Payment recorded: {customer.Name} paid {Reminders.Money(amount)} ({method})" +
                     " → hisaab clear!",
                _ => $"Payment recorded: {customer.Name} paid {Reminders.Money(amount)} ({method})" +
                     $" → {Reminders.Money(-balance)} advance held",
            };
            Print(json, new { customerId = id, paid = amount, method = method.ToString(), balance }, text);
            return 0;
        }
        case "list":
        {
            var ledger = JsonStore.Load(dbPath);
            var customers = rest.Count > 0
                ? ledger.SearchCustomers(string.Join(" ", rest))
                : ledger.Customers;
            var rows = customers.Select(c => new
            {
                c.Id, c.Name, c.Phone, c.CreditLimit, Balance = ledger.Balance(c.Id),
            }).ToList();
            var text = rows.Count == 0
                ? "No customers yet. Add one: baqidesk add-customer \"Name\" 03xx-xxxxxxx"
                : string.Join("\n", rows.Select(r =>
                    $"#{r.Id,-4} {r.Name,-24} {r.Phone,-16} " +
                    (r.Balance > 0 ? $"baqi {Reminders.Money(r.Balance)}"
                     : r.Balance < 0 ? $"advance {Reminders.Money(-r.Balance)}"
                     : "clear")));
            Print(json, rows, text);
            return 0;
        }
        case "statement":
        {
            // statement <customer-id> [file.txt]  — with a file, saves a
            // shareable/printable copy the customer can be shown.
            Need(rest, 1, "statement <customer-id> [file.txt]");
            var ledger = JsonStore.Load(dbPath);
            var id = ParseId(rest[0]);
            var lines = ledger.Statement(id);
            var text = Statements.RenderText(ledger, id, ledger.Settings.ShopName, today);
            if (rest.Count > 1)
            {
                File.WriteAllText(rest[1], text + "\n");
                Print(json, new { file = rest[1], balance = ledger.Balance(id) },
                    $"Statement saved: {rest[1]}");
                return 0;
            }
            Print(json, lines, text);
            return 0;
        }
        case "overdue":
        {
            var ledger = JsonStore.Load(dbPath);
            var overdue = ledger.Overdue(today);
            var text = overdue.Count == 0
                ? "Nobody is overdue. "
                : string.Join("\n", overdue.Select(o =>
                    $"#{o.Customer.Id,-4} {o.Customer.Name,-24} baqi {Reminders.Money(o.Balance),12}" +
                    $"  oldest due {o.OldestDueDate:dd MMM yyyy} ({o.DaysOverdue} days overdue)"));
            Print(json, overdue, text);
            return 0;
        }
        case "due-soon":
        {
            // due-soon [days]   unpaid udhaar due in the next N days (default 7)
            var ledger = JsonStore.Load(dbPath);
            var days = 7;
            if (rest.Count > 0 && (!int.TryParse(rest[0], out days) || days < 0))
                throw new ArgumentException("Usage: baqidesk due-soon [days]");
            var dueSoon = Reports.DueSoon(ledger, today, days);
            var text = dueSoon.Count == 0
                ? $"Nothing falls due in the next {days} day(s)."
                : $"Due in the next {days} day(s): " +
                  $"{Reminders.Money(dueSoon.Sum(d => d.AmountDueInWindow))} " +
                  $"from {dueSoon.Count} customer(s)\n" +
                  string.Join("\n", dueSoon.Select(d =>
                      $"#{d.Customer.Id,-4} {d.Customer.Name,-24} " +
                      $"due {Reminders.Money(d.AmountDueInWindow),12} on " +
                      $"{d.NextDueDate:dd MMM yyyy}" +
                      (d.DaysUntilDue == 0 ? " (today)"
                       : d.DaysUntilDue == 1 ? " (tomorrow)"
                       : $" (in {d.DaysUntilDue} days)") +
                      (d.Balance > d.AmountDueInWindow
                          ? $"  total baqi {Reminders.Money(d.Balance)}" : "")));
            Print(json, dueSoon, text);
            return 0;
        }
        case "summary":
        {
            var ledger = JsonStore.Load(dbPath);
            var summary = ledger.Summary(today);
            var aging = ledger.Aging(today);
            var text =
                $"Customers: {summary.Customers} ({summary.CustomersOwing} owing)\n" +
                $"Total baqi (outstanding): {Reminders.Money(summary.TotalOutstanding)}\n" +
                $"  not due yet: {Reminders.Money(aging.Current)}\n" +
                $"  1-30 days overdue: {Reminders.Money(aging.Days1To30)}\n" +
                $"  31-60 days overdue: {Reminders.Money(aging.Days31To60)}\n" +
                $"  61-90 days overdue: {Reminders.Money(aging.Days61To90)}\n" +
                $"  90+ days overdue: {Reminders.Money(aging.Over90)}\n" +
                $"Advance held for customers: {Reminders.Money(summary.AdvanceHeld)}\n" +
                $"Collected this month: {Reminders.Money(summary.CollectedThisMonth)}";
            Print(json, new { summary, aging }, text);
            return 0;
        }
        case "remind":
        {
            // remind <customer-id> [shop name...] [--en|--ur]
            // Shop name and language fall back to saved settings.
            Need(rest, 1, "remind <customer-id> [shop name...] [--en|--ur]");
            var ledger = JsonStore.Load(dbPath);
            var id = ParseId(rest[0]);
            var english = rest.Contains("--en") ||
                          (!rest.Contains("--ur") && ledger.Settings.ReminderLanguage == "en");
            var shop = string.Join(" ", rest.Skip(1).Where(a => a is not ("--en" or "--ur")));
            if (shop.Length == 0) shop = ledger.Settings.ShopName;
            if (shop.Length == 0) shop = "hamari dukaan";
            var message = english
                ? Reminders.English(ledger, id, shop, today)
                : Reminders.RomanUrdu(ledger, id, shop, today);
            Print(json, new { customerId = id, message }, message);
            return 0;
        }
        case "report":
        {
            // report [yyyy-mm]   (default: current month)
            var ledger = JsonStore.Load(dbPath);
            var (year, month) = (today.Year, today.Month);
            if (rest.Count > 0)
            {
                var parts = rest[0].Split('-');
                if (parts.Length != 2 || !int.TryParse(parts[0], out year) ||
                    !int.TryParse(parts[1], out month))
                    throw new ArgumentException("Usage: baqidesk report [yyyy-mm]");
            }
            var report = Reports.Monthly(ledger, year, month);
            var monthName = new DateOnly(year, month, 1).ToString("MMMM yyyy",
                CultureInfo.InvariantCulture);
            var methodLines = report.CollectedByMethod.Count == 0
                ? "  (no payments this month)"
                : string.Join("\n", report.CollectedByMethod
                    .OrderByDescending(kv => kv.Value)
                    .Select(kv => $"  {kv.Key}: {Reminders.Money(kv.Value)}"));
            var text =
                $"{monthName}\n" +
                $"Udhaar given: {Reminders.Money(report.CreditGiven)} ({report.CreditSales} sales)\n" +
                $"Collected: {Reminders.Money(report.Collected)} ({report.Payments} payments)\n" +
                methodLines + "\n" +
                (report.NetChange > 0
                    ? $"Total baqi grew by {Reminders.Money(report.NetChange)}"
                    : report.NetChange < 0
                        ? $"Total baqi shrank by {Reminders.Money(-report.NetChange)}"
                        : "Total baqi unchanged") +
                $"\nNew customers: {report.NewCustomers}";
            Print(json, report, text);
            return 0;
        }
        case "top":
        {
            // top [count]   biggest balances first (default 10)
            var ledger = JsonStore.Load(dbPath);
            var count = rest.Count > 0 && int.TryParse(rest[0], out var parsed) ? parsed : 10;
            var debtors = Reports.TopDebtors(ledger, count, today);
            var text = debtors.Count == 0
                ? "Nobody owes anything. Hisaab clear!"
                : string.Join("\n", debtors.Select((d, i) =>
                    $"{i + 1,2}. #{d.Customer.Id,-4} {d.Customer.Name,-24} " +
                    $"baqi {Reminders.Money(d.Balance),12}" +
                    (d.DaysOverdue > 0 ? $"  ({d.DaysOverdue} days overdue)" : "")));
            Print(json, debtors, text);
            return 0;
        }
        case "settings":
        {
            // settings                      show current settings
            // settings --shop "Name" --due-days 15 --lang en
            var ledger = JsonStore.Load(dbPath);
            if (rest.Count == 0)
            {
                var s = ledger.Settings;
                Print(json, s,
                    $"Shop name: {(s.ShopName.Length > 0 ? s.ShopName : "(not set)")}\n" +
                    $"Default due days: {s.DefaultDueDays}\n" +
                    $"Reminder language: {(s.ReminderLanguage == "en" ? "English" : "Roman Urdu")}");
                return 0;
            }
            var updated = ledger.Settings;
            for (var i = 0; i < rest.Count; i++)
            {
                switch (rest[i])
                {
                    case "--shop" when i + 1 < rest.Count:
                        updated = updated with { ShopName = rest[++i] };
                        break;
                    case "--due-days" when i + 1 < rest.Count &&
                                           int.TryParse(rest[i + 1], out var days):
                        updated = updated with { DefaultDueDays = days };
                        i++;
                        break;
                    case "--lang" when i + 1 < rest.Count:
                        updated = updated with { ReminderLanguage = rest[++i] };
                        break;
                    default:
                        throw new ArgumentException(
                            "Usage: baqidesk settings [--shop \"Name\"] [--due-days 15] [--lang ur|en]");
                }
            }
            var saved = ledger.UpdateSettings(updated);
            JsonStore.Save(ledger, dbPath);
            Print(json, saved,
                $"Settings saved: shop '{saved.ShopName}', due in {saved.DefaultDueDays} days, " +
                $"reminders in {(saved.ReminderLanguage == "en" ? "English" : "Roman Urdu")}.");
            return 0;
        }
        case "verify":
        {
            var ledger = JsonStore.Load(dbPath);
            var issues = Audit.Check(ledger);
            var text = issues.Count == 0
                ? $"Khata OK: {ledger.Customers.Count} customers, {ledger.Entries.Count} entries, no problems found."
                : $"{issues.Count} problem(s) found:\n" +
                  string.Join("\n", issues.Select(i => $"  - {i}"));
            Print(json, new { ok = issues.Count == 0, issues }, text);
            return issues.Count == 0 ? 0 : 2;
        }
        case "backup":
        {
            // backup [destination.json]   (default: timestamped copy beside the khata)
            var target = JsonStore.Backup(dbPath, rest.Count > 0 ? rest[0] : null);
            Print(json, new { backup = target }, $"Backup saved: {target}");
            return 0;
        }
        case "export":
        {
            var ledger = JsonStore.Load(dbPath);
            var csv = Csv.Export(ledger);
            if (rest.Count > 0)
            {
                File.WriteAllText(rest[0], csv);
                Console.WriteLine($"Exported {ledger.Entries.Count} entries to {rest[0]}");
            }
            else
            {
                Console.Write(csv);
            }
            return 0;
        }
        case "import":
        {
            Need(rest, 1, "import <file.csv>");
            var ledger = JsonStore.Load(dbPath);
            var count = Csv.Import(ledger, File.ReadAllText(rest[0]));
            JsonStore.Save(ledger, dbPath);
            Console.WriteLine($"Imported {count} entries for {ledger.Customers.Count} customers.");
            return 0;
        }
        default:
            Console.Error.WriteLine($"Unknown command: {command}\n");
            PrintHelp();
            return 1;
    }
}
catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException
                               or InvalidOperationException or InvalidDataException
                               or FormatException or IOException)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 2;
}

static void Need(List<string> rest, int count, string usage)
{
    if (rest.Count < count)
        throw new ArgumentException($"Usage: baqidesk {usage}");
}

static int ParseId(string value) =>
    int.TryParse(value, out var id)
        ? id
        : throw new ArgumentException($"'{value}' is not a customer id. Run: baqidesk list");

static decimal ParseMoney(string value) =>
    decimal.TryParse(value.Replace(",", ""), NumberStyles.Number,
        CultureInfo.InvariantCulture, out var amount)
        ? amount
        : throw new ArgumentException($"'{value}' is not an amount.");

static void Print(bool json, object payload, string text)
{
    if (json)
        Console.WriteLine(JsonSerializer.Serialize(payload,
            new JsonSerializerOptions { WriteIndented = true }));
    else
        Console.WriteLine(text);
}

static void PrintHelp()
{
    Console.WriteLine("""
        BaqiDesk — offline udhaar/khata tracker for small shops

        Usage: baqidesk <command> [--db file.json] [--json]

          add-customer "Name" phone [credit-limit]   open a khata
          credit <id> <amount> [due-in-days] [note]  record udhaar (default due: 30 days)
          pay <id> <amount> [cash|jazzcash|easypaisa|bank] [note]
          list [search]                              customers and balances
          statement <id> [file.txt]                  full khata; with a file, saves a shareable copy
          overdue                                    who is past their due date
          due-soon [days]                            udhaar falling due soon (default 7 days)
          summary                                    totals + aging buckets
          report [yyyy-mm]                           monthly udhaar vs collected, by method
          top [count]                                biggest balances first
          remind <id> [shop name] [--en|--ur]        WhatsApp-ready reminder text
          settings [--shop "Name"] [--due-days 15] [--lang ur|en]
          verify                                     integrity check over the khata file
          backup [file.json]                         timestamped copy, never overwrites
          export [file.csv]                          CSV export (stdout if no file)
          import <file.csv>                          import into an empty khata
          demo                                       sample shop report, nothing saved
        """);
}

static int Demo(DateOnly today, bool json)
{
    var ledger = new Ledger();
    var ahmed = ledger.AddCustomer("Ahmed Raza", "0300-1234567", 20000, today.AddDays(-70));
    var fatima = ledger.AddCustomer("Fatima Bibi", "0321-7654321", 10000, today.AddDays(-50));
    var bilal = ledger.AddCustomer("Bilal Hussain", "0333-5550199", 5000, today.AddDays(-20));

    ledger.AddCreditSale(ahmed.Id, 8500, today.AddDays(-65), today.AddDays(-35), "monthly rashan");
    ledger.RecordPayment(ahmed.Id, 3000, today.AddDays(-40), PaymentMethod.Cash, "");
    ledger.AddCreditSale(ahmed.Id, 4200, today.AddDays(-10), today.AddDays(20), "atta + cheeni");
    ledger.AddCreditSale(fatima.Id, 6700, today.AddDays(-45), today.AddDays(-15), "school copies + uniform");
    ledger.RecordPayment(fatima.Id, 2000, today.AddDays(-5), PaymentMethod.JazzCash, "");
    ledger.AddCreditSale(bilal.Id, 1800, today.AddDays(-3), today.AddDays(27), "mobile accessories");
    ledger.RecordPayment(bilal.Id, 2500, today.AddDays(-1), PaymentMethod.Easypaisa, "advance bhi de diya");

    var summary = ledger.Summary(today);
    var aging = ledger.Aging(today);
    var overdue = ledger.Overdue(today);
    var reminder = Reminders.RomanUrdu(ledger, ahmed.Id, "Malik General Store", today);

    if (json)
    {
        Console.WriteLine(JsonSerializer.Serialize(
            new { summary, aging, overdue, reminder },
            new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }

    Console.WriteLine("BaqiDesk demo — Malik General Store (sample data, nothing saved)\n");
    foreach (var customer in ledger.Customers)
    {
        var balance = ledger.Balance(customer.Id);
        Console.WriteLine($"#{customer.Id} {customer.Name,-16} " +
            (balance > 0 ? $"baqi {Reminders.Money(balance)}"
             : balance < 0 ? $"advance {Reminders.Money(-balance)}" : "clear"));
    }
    Console.WriteLine($"\nTotal baqi: {Reminders.Money(summary.TotalOutstanding)}" +
                      $"  |  overdue: {Reminders.Money(summary.TotalOverdue)}" +
                      $"  |  advance held: {Reminders.Money(summary.AdvanceHeld)}");
    Console.WriteLine($"Aging: current {Reminders.Money(aging.Current)}," +
                      $" 1-30d {Reminders.Money(aging.Days1To30)}," +
                      $" 31-60d {Reminders.Money(aging.Days31To60)}," +
                      $" 61-90d {Reminders.Money(aging.Days61To90)}," +
                      $" 90+d {Reminders.Money(aging.Over90)}");
    Console.WriteLine("\nReminder text for Ahmed (paste into WhatsApp):");
    Console.WriteLine(reminder);
    return 0;
}
