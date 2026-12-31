using System.Text.Json;
using System.Text.Json.Serialization;

namespace BaqiDesk.Core;

/// <summary>
/// Local JSON persistence with atomic writes: the new file is written to a
/// temp file in the same folder, then moved over the old one, so a power
/// cut mid-save cannot leave a half-written khata. No account, no cloud —
/// the shop's records stay on the shop's computer.
/// </summary>
public static class JsonStore
{
    private sealed record Snapshot(
        int Version,
        List<Customer> Customers,
        List<Entry> Entries);

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static Ledger Load(string path)
    {
        var ledger = new Ledger();
        if (!File.Exists(path))
            return ledger;

        var json = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(json))
            return ledger;

        Snapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<Snapshot>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(
                $"Khata file '{path}' is damaged and was NOT overwritten. " +
                $"Restore it from a backup or export. ({ex.Message})", ex);
        }
        if (snapshot is null)
            return ledger;
        if (snapshot.Version != 1)
            throw new InvalidDataException(
                $"Khata file '{path}' has unsupported version {snapshot.Version}.");

        ledger.Restore(snapshot.Customers, snapshot.Entries);
        return ledger;
    }

    public static void Save(Ledger ledger, string path)
    {
        var snapshot = new Snapshot(1, ledger.Customers.ToList(), ledger.Entries.ToList());
        var json = JsonSerializer.Serialize(snapshot, Options);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(temp, json);
        File.Move(temp, path, overwrite: true);
    }
}
