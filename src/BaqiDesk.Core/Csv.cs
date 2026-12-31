using System.Globalization;
using System.Text;

namespace BaqiDesk.Core;

/// <summary>
/// CSV export/import so the khata is never locked inside BaqiDesk:
/// open it in Excel, hand it to an accountant, or move it to another tool.
/// Import is all-or-nothing — one bad line imports nothing.
/// </summary>
public static class Csv
{
    public const string Header =
        "entry_id,customer_id,customer_name,phone,kind,amount,date,due_date,method,note";

    public static string Export(Ledger ledger)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Header);
        foreach (var entry in ledger.Entries.OrderBy(e => e.Id))
        {
            var customer = ledger.GetCustomer(entry.CustomerId);
            sb.AppendLine(string.Join(",",
                entry.Id,
                entry.CustomerId,
                Escape(customer.Name),
                Escape(customer.Phone),
                entry.Kind,
                entry.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                entry.Date.ToString("yyyy-MM-dd"),
                entry.DueDate?.ToString("yyyy-MM-dd") ?? "",
                entry.Method?.ToString() ?? "",
                Escape(entry.Note)));
        }
        return sb.ToString();
    }

    /// <summary>Import entries into an empty ledger, recreating customers
    /// from the name/phone columns. Returns the number of entries imported.</summary>
    public static int Import(Ledger ledger, string csv)
    {
        if (ledger.Customers.Count > 0)
            throw new InvalidOperationException(
                "Import needs an empty khata, so existing balances are never mixed up.");

        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count == 0 || lines[0] != Header)
            throw new InvalidDataException($"CSV must start with the header: {Header}");

        // Parse everything first; only touch the ledger when all lines are valid.
        var parsed = new List<(int CustomerId, string Name, string Phone, EntryKind Kind,
            decimal Amount, DateOnly Date, DateOnly? Due, PaymentMethod? Method, string Note)>();
        for (var i = 1; i < lines.Count; i++)
        {
            var fields = ParseLine(lines[i]);
            if (fields.Count != 10)
                throw new InvalidDataException($"Line {i + 1}: expected 10 columns, got {fields.Count}.");
            try
            {
                parsed.Add((
                    int.Parse(fields[1], CultureInfo.InvariantCulture),
                    fields[2],
                    fields[3],
                    Enum.Parse<EntryKind>(fields[4]),
                    decimal.Parse(fields[5], CultureInfo.InvariantCulture),
                    DateOnly.ParseExact(fields[6], "yyyy-MM-dd"),
                    fields[7].Length == 0 ? null : DateOnly.ParseExact(fields[7], "yyyy-MM-dd"),
                    fields[8].Length == 0 ? null : Enum.Parse<PaymentMethod>(fields[8]),
                    fields[9]));
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            {
                throw new InvalidDataException($"Line {i + 1} is not valid: {ex.Message}", ex);
            }
        }

        var idMap = new Dictionary<int, int>();
        foreach (var row in parsed)
        {
            if (!idMap.TryGetValue(row.CustomerId, out var newId))
            {
                var customer = ledger.AddCustomer(row.Name, row.Phone, 0, row.Date);
                newId = customer.Id;
                idMap[row.CustomerId] = newId;
            }
            if (row.Kind == EntryKind.CreditSale)
                ledger.AddCreditSale(newId, row.Amount, row.Date, row.Due, row.Note);
            else
                ledger.RecordPayment(newId, row.Amount, row.Date,
                    row.Method ?? PaymentMethod.Cash, row.Note);
        }
        return parsed.Count;
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    internal static List<string> ParseLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (inQuotes)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (ch == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }
        fields.Add(current.ToString());
        return fields;
    }
}
