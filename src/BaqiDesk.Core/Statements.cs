using System.Text;

namespace BaqiDesk.Core;

/// <summary>
/// A customer's full khata as plain text the shopkeeper can print, save,
/// or paste into WhatsApp when a customer asks "mera hisaab dikhao".
/// Same numbers as the ledger — this only formats them.
/// </summary>
public static class Statements
{
    public static string RenderText(Ledger ledger, int customerId, string shopName, DateOnly asOf)
    {
        var customer = ledger.GetCustomer(customerId);
        var lines = ledger.Statement(customerId);
        var balance = ledger.Balance(customerId);
        var shop = shopName.Length > 0 ? shopName : "BaqiDesk khata";

        var sb = new StringBuilder();
        sb.AppendLine(shop);
        sb.AppendLine($"Khata statement — {customer.Name} ({customer.Phone})");
        sb.AppendLine($"As of {asOf:dd MMM yyyy}");
        sb.AppendLine(new string('-', 56));

        if (lines.Count == 0)
        {
            sb.AppendLine("(no entries yet)");
        }
        foreach (var line in lines)
        {
            var kind = line.Entry.Kind == EntryKind.CreditSale ? "udhaar " : "payment";
            sb.AppendLine(
                $"{line.Entry.Date:yyyy-MM-dd}  {kind} {Reminders.Money(line.Entry.Amount),12}" +
                $"  balance {Reminders.Money(line.RunningBalance),12}" +
                (line.Entry.Note.Length > 0 ? $"  {line.Entry.Note}" : ""));
        }

        sb.AppendLine(new string('-', 56));
        var totalUdhaar = lines
            .Where(l => l.Entry.Kind == EntryKind.CreditSale)
            .Sum(l => l.Entry.Amount);
        var totalPaid = lines
            .Where(l => l.Entry.Kind == EntryKind.Payment)
            .Sum(l => l.Entry.Amount);
        sb.AppendLine($"Total udhaar: {Reminders.Money(totalUdhaar)}");
        sb.AppendLine($"Total paid:   {Reminders.Money(totalPaid)}");
        sb.AppendLine(balance switch
        {
            > 0 => $"Baqi (still owed): {Reminders.Money(balance)}",
            < 0 => $"Advance held: {Reminders.Money(-balance)}",
            _ => "Hisaab clear — nothing owed.",
        });

        var overdue = ledger.Overdue(asOf).FirstOrDefault(o => o.Customer.Id == customerId);
        if (overdue is not null)
            sb.AppendLine(
                $"Note: oldest unpaid udhaar was due {overdue.OldestDueDate:dd MMM yyyy} " +
                $"({overdue.DaysOverdue} days overdue).");
        return sb.ToString().TrimEnd();
    }
}
