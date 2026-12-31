namespace BaqiDesk.Core;

/// <summary>One month of shop activity: how much udhaar went out, how much
/// came back (split by cash / JazzCash / Easypaisa / bank so the drawer and
/// wallets reconcile), and whether the total baqi grew or shrank.</summary>
public sealed record MonthlyReport(
    int Year,
    int Month,
    decimal CreditGiven,
    decimal Collected,
    IReadOnlyDictionary<PaymentMethod, decimal> CollectedByMethod,
    int NewCustomers,
    int CreditSales,
    int Payments)
{
    /// <summary>Positive = outstanding grew this month; negative = the
    /// shop collected more than it gave out.</summary>
    public decimal NetChange => CreditGiven - Collected;
}

/// <summary>One customer whose unpaid udhaar falls due inside the coming
/// window — the list a shopkeeper works BEFORE money goes overdue.</summary>
public sealed record DueSoonCustomer(
    Customer Customer,
    decimal AmountDueInWindow,
    decimal Balance,
    DateOnly NextDueDate,
    int DaysUntilDue);

/// <summary>One row of the "biggest baqi" list.</summary>
public sealed record TopDebtor(
    Customer Customer,
    decimal Balance,
    DateOnly? OldestDueDate,
    int DaysOverdue);

public static class Reports
{
    public static MonthlyReport Monthly(Ledger ledger, int year, int month)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be 1-12.");

        var entries = ledger.Entries
            .Where(e => e.Date.Year == year && e.Date.Month == month)
            .ToList();
        var credits = entries.Where(e => e.Kind == EntryKind.CreditSale).ToList();
        var payments = entries.Where(e => e.Kind == EntryKind.Payment).ToList();

        var byMethod = payments
            .GroupBy(p => p.Method ?? PaymentMethod.Other)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        return new MonthlyReport(
            Year: year,
            Month: month,
            CreditGiven: credits.Sum(c => c.Amount),
            Collected: payments.Sum(p => p.Amount),
            CollectedByMethod: byMethod,
            NewCustomers: ledger.Customers.Count(
                c => c.OpenedOn.Year == year && c.OpenedOn.Month == month),
            CreditSales: credits.Count,
            Payments: payments.Count);
    }

    /// <summary>Largest balances first — the short list a shopkeeper works
    /// through when cash is tight. Ties break by oldest due date.</summary>
    public static IReadOnlyList<TopDebtor> TopDebtors(Ledger ledger, int count, DateOnly asOf)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), "Count must be at least 1.");

        return ledger.Customers
            .Select(c => (Customer: c, Balance: ledger.Balance(c.Id)))
            .Where(x => x.Balance > 0)
            .Select(x =>
            {
                var unpaid = ledger.UnpaidCredit(x.Customer.Id);
                DateOnly? oldestDue = unpaid.Count == 0
                    ? null
                    : unpaid.Min(u => u.Credit.DueDate ?? u.Credit.Date);
                return new TopDebtor(
                    x.Customer,
                    x.Balance,
                    oldestDue,
                    oldestDue is { } due
                        ? Math.Max(0, asOf.DayNumber - due.DayNumber)
                        : 0);
            })
            .OrderByDescending(d => d.Balance)
            .ThenBy(d => d.OldestDueDate ?? DateOnly.MaxValue)
            .Take(count)
            .ToList();
    }

    /// <summary>
    /// Unpaid udhaar falling due in the next <paramref name="days"/> days
    /// (today included, already-overdue excluded — that is the overdue
    /// list's job). FIFO allocation decides what is still unpaid, so a
    /// partly-paid sale only shows its remaining amount. Soonest first.
    /// </summary>
    public static IReadOnlyList<DueSoonCustomer> DueSoon(
        Ledger ledger, DateOnly asOf, int days)
    {
        if (days < 0)
            throw new ArgumentOutOfRangeException(nameof(days), "Days cannot be negative.");
        var until = asOf.AddDays(days);
        var result = new List<DueSoonCustomer>();
        foreach (var customer in ledger.Customers)
        {
            var inWindow = ledger.UnpaidCredit(customer.Id)
                .Select(u => (u.Credit, u.Unpaid,
                    Due: u.Credit.DueDate ?? u.Credit.Date))
                .Where(u => u.Due >= asOf && u.Due <= until)
                .ToList();
            if (inWindow.Count == 0)
                continue;
            var nextDue = inWindow.Min(u => u.Due);
            result.Add(new DueSoonCustomer(
                customer,
                inWindow.Sum(u => u.Unpaid),
                ledger.Balance(customer.Id),
                nextDue,
                nextDue.DayNumber - asOf.DayNumber));
        }
        return result
            .OrderBy(d => d.NextDueDate)
            .ThenByDescending(d => d.AmountDueInWindow)
            .ToList();
    }
}
