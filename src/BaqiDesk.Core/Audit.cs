namespace BaqiDesk.Core;

/// <summary>
/// Integrity check over a loaded khata. The CLI can never write these
/// problems, but a hand-edited or partially restored file can contain
/// them — and a shopkeeper should hear about it from `verify`, not
/// discover it during a dispute with a customer.
/// </summary>
public static class Audit
{
    /// <summary>Returns one plain-language line per problem found;
    /// an empty list means the khata is consistent.</summary>
    public static IReadOnlyList<string> Check(Ledger ledger)
    {
        var issues = new List<string>();

        foreach (var group in ledger.Customers.GroupBy(c => c.Id).Where(g => g.Count() > 1))
            issues.Add($"Customer id {group.Key} appears {group.Count()} times.");

        foreach (var group in ledger.Entries.GroupBy(e => e.Id).Where(g => g.Count() > 1))
            issues.Add($"Entry id {group.Key} appears {group.Count()} times.");

        var phones = new Dictionary<string, Customer>();
        foreach (var customer in ledger.Customers)
        {
            if (string.IsNullOrWhiteSpace(customer.Name))
                issues.Add($"Customer #{customer.Id} has no name.");
            if (customer.CreditLimit < 0)
                issues.Add($"Customer #{customer.Id} ({customer.Name}) has a negative credit limit.");

            var phone = Ledger.NormalizePhone(customer.Phone);
            if (phone.Length == 0)
                continue;
            if (phones.TryGetValue(phone, out var other))
                issues.Add($"Customers #{other.Id} ({other.Name}) and #{customer.Id} " +
                           $"({customer.Name}) share phone {customer.Phone}.");
            else
                phones[phone] = customer;
        }

        var customerIds = ledger.Customers.Select(c => c.Id).ToHashSet();
        foreach (var entry in ledger.Entries)
        {
            if (!customerIds.Contains(entry.CustomerId))
                issues.Add($"Entry #{entry.Id} belongs to missing customer #{entry.CustomerId}.");
            if (entry.Amount <= 0)
                issues.Add($"Entry #{entry.Id} has a non-positive amount ({entry.Amount}).");
            if (decimal.Round(entry.Amount, 2) != entry.Amount)
                issues.Add($"Entry #{entry.Id} amount {entry.Amount} has more than 2 decimal places.");
            if (entry.Kind == EntryKind.Payment && entry.Method is null)
                issues.Add($"Payment entry #{entry.Id} has no payment method recorded.");
            if (entry.DueDate is { } due && due < entry.Date)
                issues.Add($"Entry #{entry.Id} is due {due:yyyy-MM-dd}, before its own date {entry.Date:yyyy-MM-dd}.");
        }

        return issues;
    }
}
