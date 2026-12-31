using System.Globalization;

namespace BaqiDesk.Core;

/// <summary>
/// Polite payment-reminder text the shopkeeper can paste into WhatsApp.
/// BaqiDesk never sends messages itself — the owner reads it, edits it if
/// they want, and sends it from their own number.
/// </summary>
public static class Reminders
{
    public static string Money(decimal amount) =>
        "Rs " + amount.ToString("#,##0.##", CultureInfo.InvariantCulture);

    /// <summary>Roman Urdu reminder — the way most shopkeepers actually
    /// message their customers.</summary>
    public static string RomanUrdu(Ledger ledger, int customerId, string shopName, DateOnly asOf)
    {
        var customer = ledger.GetCustomer(customerId);
        var balance = ledger.Balance(customerId);
        if (balance <= 0)
            return $"Assalam-o-Alaikum {customer.Name} bhai, aap ka hisaab bilkul clear hai. " +
                   $"Shukriya! — {shopName}";

        var oldest = ledger.UnpaidCredit(customerId)
            .Select(u => u.Credit.DueDate ?? u.Credit.Date)
            .DefaultIfEmpty(asOf)
            .Min();
        var dueText = oldest < asOf
            ? $"jo {oldest:dd MMM} se baqi hai"
            : $"jo {oldest:dd MMM} tak ada karna hai";
        return $"Assalam-o-Alaikum {customer.Name} bhai, umeed hai khairiyat se honge. " +
               $"Aap ke khaate mein {Money(balance)} baqi hain, {dueText}. " +
               $"Jab sahulat ho to ada kar dijiye ga, ya kuch hissa bhi chalega. " +
               $"Shukriya! — {shopName}";
    }

    public static string English(Ledger ledger, int customerId, string shopName, DateOnly asOf)
    {
        var customer = ledger.GetCustomer(customerId);
        var balance = ledger.Balance(customerId);
        if (balance <= 0)
            return $"Hello {customer.Name}, your account with {shopName} is fully settled. Thank you!";

        var oldest = ledger.UnpaidCredit(customerId)
            .Select(u => u.Credit.DueDate ?? u.Credit.Date)
            .DefaultIfEmpty(asOf)
            .Min();
        var dueText = oldest < asOf
            ? $"outstanding since {oldest:dd MMM yyyy}"
            : $"due by {oldest:dd MMM yyyy}";
        return $"Hello {customer.Name}, a friendly reminder from {shopName}: " +
               $"your balance is {Money(balance)}, {dueText}. " +
               $"A partial payment is also welcome. Thank you!";
    }
}
