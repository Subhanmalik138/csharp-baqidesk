namespace BaqiDesk.Core;

/// <summary>
/// The khata itself: customers, credit sales and payments, with balances,
/// statements, FIFO aging and overdue detection. Pure in-memory logic —
/// persistence lives in <see cref="JsonStore"/>.
/// </summary>
public sealed class Ledger
{
    private readonly List<Customer> _customers = new();
    private readonly List<Entry> _entries = new();
    private int _nextCustomerId = 1;
    private int _nextEntryId = 1;

    public IReadOnlyList<Customer> Customers => _customers;
    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>Shop preferences (name, default due days, reminder
    /// language). Saved with the khata; defaults apply until set.</summary>
    public ShopSettings Settings { get; private set; } = ShopSettings.Default;

    public ShopSettings UpdateSettings(ShopSettings settings)
    {
        Settings = settings.Validated();
        return Settings;
    }

    // ---- customers -------------------------------------------------------

    public Customer AddCustomer(string name, string phone, decimal creditLimit, DateOnly openedOn)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Customer name is required.", nameof(name));
        if (creditLimit < 0)
            throw new ArgumentOutOfRangeException(nameof(creditLimit), "Credit limit cannot be negative.");

        var normalizedPhone = NormalizePhone(phone);
        if (normalizedPhone.Length > 0 &&
            _customers.Any(c => NormalizePhone(c.Phone) == normalizedPhone))
        {
            throw new InvalidOperationException(
                $"A customer with phone {phone} already exists. " +
                "Two khatas for one person is how balances get disputed.");
        }

        var customer = new Customer(_nextCustomerId++, name.Trim(), phone.Trim(), creditLimit, openedOn);
        _customers.Add(customer);
        return customer;
    }

    public Customer GetCustomer(int id) =>
        _customers.FirstOrDefault(c => c.Id == id)
        ?? throw new KeyNotFoundException($"No customer with id {id}.");

    public IReadOnlyList<Customer> SearchCustomers(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return _customers;
        var q = query.Trim();
        var digits = NormalizePhone(q);
        return _customers
            .Where(c => c.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || (digits.Length > 0 && NormalizePhone(c.Phone).Contains(digits)))
            .ToList();
    }

    // ---- entries ---------------------------------------------------------

    /// <summary>Record goods taken on credit. The sale is always recorded —
    /// refusing to write it down is how udhaar gets lost — but the result
    /// flags when the new balance crosses the customer's credit limit.</summary>
    public CreditResult AddCreditSale(int customerId, decimal amount, DateOnly date,
        DateOnly? dueDate, string note)
    {
        var customer = GetCustomer(customerId);
        ValidateAmount(amount);
        var entry = new Entry(_nextEntryId++, customerId, EntryKind.CreditSale,
            amount, date, dueDate, null, note.Trim());
        _entries.Add(entry);
        var balance = Balance(customerId);
        var overLimit = customer.CreditLimit > 0 && balance > customer.CreditLimit;
        return new CreditResult(entry, balance, overLimit);
    }

    /// <summary>Record money received. Partial payments are normal; paying
    /// more than the balance leaves an advance for the next purchase.</summary>
    public Entry RecordPayment(int customerId, decimal amount, DateOnly date,
        PaymentMethod method, string note)
    {
        GetCustomer(customerId);
        ValidateAmount(amount);
        var entry = new Entry(_nextEntryId++, customerId, EntryKind.Payment,
            amount, date, null, method, note.Trim());
        _entries.Add(entry);
        return entry;
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");
        if (decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Amount can have at most 2 decimal places (paisa).", nameof(amount));
    }

    // ---- balances & statements ------------------------------------------

    public decimal Balance(int customerId)
    {
        GetCustomer(customerId);
        return _entries.Where(e => e.CustomerId == customerId)
            .Sum(e => e.Kind == EntryKind.CreditSale ? e.Amount : -e.Amount);
    }

    public IReadOnlyList<StatementLine> Statement(int customerId)
    {
        GetCustomer(customerId);
        var running = 0m;
        var lines = new List<StatementLine>();
        foreach (var entry in _entries.Where(e => e.CustomerId == customerId)
                     .OrderBy(e => e.Date).ThenBy(e => e.Id))
        {
            running += entry.Kind == EntryKind.CreditSale ? entry.Amount : -entry.Amount;
            lines.Add(new StatementLine(entry, running));
        }
        return lines;
    }

    // ---- aging & overdue (FIFO) ------------------------------------------

    /// <summary>
    /// Unpaid credit per customer, oldest first. Payments (and advances)
    /// clear the oldest credit sale first — FIFO — so the age of what is
    /// still owed is honest instead of flattering.
    /// </summary>
    public IReadOnlyList<(Entry Credit, decimal Unpaid)> UnpaidCredit(int customerId)
    {
        GetCustomer(customerId);
        var credits = _entries
            .Where(e => e.CustomerId == customerId && e.Kind == EntryKind.CreditSale)
            .OrderBy(e => e.Date).ThenBy(e => e.Id)
            .ToList();
        var paidPool = _entries
            .Where(e => e.CustomerId == customerId && e.Kind == EntryKind.Payment)
            .Sum(e => e.Amount);

        var result = new List<(Entry, decimal)>();
        foreach (var credit in credits)
        {
            var covered = Math.Min(paidPool, credit.Amount);
            paidPool -= covered;
            var unpaid = credit.Amount - covered;
            if (unpaid > 0)
                result.Add((credit, unpaid));
        }
        return result;
    }

    public AgingReport Aging(DateOnly asOf)
    {
        decimal current = 0, d1 = 0, d31 = 0, d61 = 0, over90 = 0, advance = 0;
        foreach (var customer in _customers)
        {
            var balance = Balance(customer.Id);
            if (balance < 0)
                advance += -balance;
            foreach (var (credit, unpaid) in UnpaidCredit(customer.Id))
            {
                var due = credit.DueDate ?? credit.Date;
                var days = asOf.DayNumber - due.DayNumber;
                switch (days)
                {
                    case <= 0: current += unpaid; break;
                    case <= 30: d1 += unpaid; break;
                    case <= 60: d31 += unpaid; break;
                    case <= 90: d61 += unpaid; break;
                    default: over90 += unpaid; break;
                }
            }
        }
        return new AgingReport(current, d1, d31, d61, over90, advance);
    }

    public IReadOnlyList<OverdueCustomer> Overdue(DateOnly asOf)
    {
        var result = new List<OverdueCustomer>();
        foreach (var customer in _customers)
        {
            var unpaid = UnpaidCredit(customer.Id)
                .Where(u => (u.Credit.DueDate ?? u.Credit.Date) < asOf)
                .ToList();
            if (unpaid.Count == 0)
                continue;
            var oldestDue = unpaid.Min(u => u.Credit.DueDate ?? u.Credit.Date);
            result.Add(new OverdueCustomer(
                customer, Balance(customer.Id), oldestDue,
                asOf.DayNumber - oldestDue.DayNumber));
        }
        return result.OrderByDescending(o => o.DaysOverdue).ToList();
    }

    public ShopSummary Summary(DateOnly asOf)
    {
        var aging = Aging(asOf);
        var collected = _entries
            .Where(e => e.Kind == EntryKind.Payment
                        && e.Date.Year == asOf.Year && e.Date.Month == asOf.Month)
            .Sum(e => e.Amount);
        return new ShopSummary(
            Customers: _customers.Count,
            CustomersOwing: _customers.Count(c => Balance(c.Id) > 0),
            TotalOutstanding: aging.TotalOutstanding,
            TotalOverdue: aging.TotalOverdue,
            AdvanceHeld: aging.AdvanceHeld,
            CollectedThisMonth: collected);
    }

    // ---- restore (used by JsonStore) --------------------------------------

    internal void Restore(IEnumerable<Customer> customers, IEnumerable<Entry> entries,
        ShopSettings? settings = null)
    {
        Settings = (settings ?? ShopSettings.Default).Validated();
        _customers.Clear();
        _entries.Clear();
        _customers.AddRange(customers);
        _entries.AddRange(entries);
        _nextCustomerId = _customers.Count == 0 ? 1 : _customers.Max(c => c.Id) + 1;
        _nextEntryId = _entries.Count == 0 ? 1 : _entries.Max(e => e.Id) + 1;
    }

    internal static string NormalizePhone(string phone) =>
        new(phone.Where(char.IsDigit).ToArray());
}
