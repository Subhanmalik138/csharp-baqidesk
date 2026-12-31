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
    // Version 1: customers + entries. Version 2 adds shop settings.
    // Version 1 files still load (settings default) and are upgraded
    // to version 2 on the next save — no khata is ever stranded.
    private sealed record Snapshot(
        int Version,
        List<Customer> Customers,
        List<Entry> Entries,
        ShopSettings? Settings = null);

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
        if (snapshot.Version is not (1 or 2))
            throw new InvalidDataException(
                $"Khata file '{path}' has unsupported version {snapshot.Version}.");

        ledger.Restore(snapshot.Customers, snapshot.Entries, snapshot.Settings);
        return ledger;
    }

    public static void Save(Ledger ledger, string path)
    {
        var snapshot = new Snapshot(2, ledger.Customers.ToList(), ledger.Entries.ToList(),
            ledger.Settings);
        var json = JsonSerializer.Serialize(snapshot, Options);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(temp, json);
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Copies the khata file to a timestamped backup beside it
    /// (or to <paramref name="destination"/> when given). Never overwrites
    /// an existing backup — a backup you silently replaced is not a backup.
    /// Returns the backup path.</summary>
    public static string Backup(string path, string? destination = null)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"No khata file at '{path}' yet — nothing to back up.", path);

        var target = destination ?? Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(path))!,
            $"{Path.GetFileNameWithoutExtension(path)}-" +
            $"{DateTime.Now:yyyyMMdd-HHmmss}{Path.GetExtension(path)}");
        if (File.Exists(target))
            throw new IOException($"Backup '{target}' already exists; not overwriting it.");

        var directory = Path.GetDirectoryName(Path.GetFullPath(target))!;
        Directory.CreateDirectory(directory);
        File.Copy(path, target);
        return target;
    }
}
