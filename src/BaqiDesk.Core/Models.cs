namespace BaqiDesk.Core;

/// <summary>How money moved. Recorded on every payment so the cash drawer,
/// JazzCash/Easypaisa wallet and the ledger can be reconciled.</summary>
public enum PaymentMethod
{
    Cash,
    JazzCash,
    Easypaisa,
    Bank,
    Other,
}

public enum EntryKind
{
    /// <summary>Goods taken on credit (udhaar). Increases what the customer owes.</summary>
    CreditSale,

    /// <summary>Money received from the customer. Decreases what they owe;
    /// overpayment becomes an advance held for them.</summary>
    Payment,
}

/// <summary>One customer with a khata. IDs never repeat, even when two
/// customers share a name — that is the first way a paper khata breaks.</summary>
public sealed record Customer(
    int Id,
    string Name,
    string Phone,
    decimal CreditLimit,
    DateOnly OpenedOn);

/// <summary>One line in a customer's khata. Amount is always positive;
/// the kind decides the direction.</summary>
public sealed record Entry(
    int Id,
    int CustomerId,
    EntryKind Kind,
    decimal Amount,
    DateOnly Date,
    DateOnly? DueDate,
    PaymentMethod? Method,
    string Note);

/// <summary>A statement line: the entry plus the running balance after it.
/// Positive balance = customer owes the shop. Negative = advance held.</summary>
public sealed record StatementLine(Entry Entry, decimal RunningBalance);

/// <summary>Result of adding a credit sale, including whether the new
/// balance crossed the customer's credit limit.</summary>
public sealed record CreditResult(Entry Entry, decimal NewBalance, bool OverLimit);

/// <summary>Receivables aging: unpaid credit grouped by how long it has
/// been outstanding past its due date (FIFO allocation).</summary>
public sealed record AgingReport(
    decimal Current,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90,
    decimal AdvanceHeld)
{
    public decimal TotalOutstanding => Current + Days1To30 + Days31To60 + Days61To90 + Over90;
    public decimal TotalOverdue => Days1To30 + Days31To60 + Days61To90 + Over90;
}

/// <summary>One customer who owes money past a due date.</summary>
public sealed record OverdueCustomer(
    Customer Customer,
    decimal Balance,
    DateOnly OldestDueDate,
    int DaysOverdue);

/// <summary>Shop-wide totals for the dashboard.</summary>
public sealed record ShopSummary(
    int Customers,
    int CustomersOwing,
    decimal TotalOutstanding,
    decimal TotalOverdue,
    decimal AdvanceHeld,
    decimal CollectedThisMonth);
