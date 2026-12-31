namespace BaqiDesk.Core;

/// <summary>
/// Shop-level preferences saved inside the khata file itself, so the
/// shopkeeper sets them once instead of retyping the shop name on every
/// reminder and the due-days on every credit sale.
/// </summary>
public sealed record ShopSettings(
    string ShopName,
    int DefaultDueDays,
    string ReminderLanguage)
{
    public static ShopSettings Default => new("", 30, "ur");

    /// <summary>Returns a validated copy, or throws with a plain reason.</summary>
    public ShopSettings Validated()
    {
        if (DefaultDueDays is < 1 or > 365)
            throw new ArgumentOutOfRangeException(nameof(DefaultDueDays),
                "Default due days must be between 1 and 365.");
        var language = ReminderLanguage.Trim().ToLowerInvariant();
        if (language is not ("ur" or "en"))
            throw new ArgumentException(
                "Reminder language must be 'ur' (Roman Urdu) or 'en' (English).",
                nameof(ReminderLanguage));
        return this with { ShopName = ShopName.Trim(), ReminderLanguage = language };
    }
}
