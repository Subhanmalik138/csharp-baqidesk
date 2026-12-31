# BaqiDesk — Offline Udhaar Khata & Customer Credit Tracker for Small Shops (C#)

![BaqiDesk dashboard: total baqi, overdue amount and aging buckets](docs/demo.png)

Paper khata works with ten regular customers. It breaks with a hundred:
partial payments scribbled over old balances, two customers with the same
name on one page, no due dates, and nobody able to say how much udhaar is
actually out in the market. BaqiDesk is the small, offline fix — one khata
per customer, every credit sale and payment recorded with its date and
method, and an honest answer to "kis ka kitna baqi hai?" in one command.

No account. No cloud. No subscription. Your shop's records stay in one JSON
file on your own computer, and CSV export means they are never locked in.

## Features

- **Customer khatas with real IDs** — same-name customers never merge;
  duplicate phone numbers are rejected before they create a dispute.
- **Credit sales with due dates and credit limits** — crossing a limit is
  flagged loudly, but the sale is still recorded (an unrecorded sale is
  the one that gets lost).
- **Partial payments and advances** — pay Rs 2,000 of Rs 5,000, or pay
  extra and hold an advance for the next purchase.
- **Payment method on every payment** — cash, JazzCash, Easypaisa or bank,
  so the drawer, the wallet and the ledger can be reconciled.
- **Aging report (FIFO)** — payments clear the oldest credit first, so
  "31–60 days overdue" means the money really is that old.
- **Overdue list** — who is past their due date, oldest first.
- **Due-soon list** — unpaid udhaar falling due in the next N days
  (default 7), so collection starts before money goes overdue.
- **Shareable statement** — a customer's full khata as plain text
  (`statement <id> file.txt`) to print or paste into WhatsApp when
  they ask "mera hisaab dikhao".
- **WhatsApp-ready reminder text** — polite Roman Urdu or English, with the
  exact balance. BaqiDesk never sends messages; you read it and send it
  from your own number.
- **Monthly report** — udhaar given vs collected, split by cash /
  JazzCash / Easypaisa / bank, so the drawer and the wallets reconcile
  at month end. Plus a **top debtors** list: biggest balances first.
- **Shop settings saved in the khata** — shop name, default due days and
  reminder language are set once, not retyped on every command. Older
  khata files load with defaults and upgrade on the next save.
- **Verify + backup** — an integrity check that flags hand-edited damage
  (duplicate phones, orphan entries, negative amounts) in plain words,
  and a timestamped backup copy that never overwrites an older backup.
- **CSV export/import** — open your khata in Excel or hand it to an
  accountant. Import is all-or-nothing: one bad line imports nothing.
- **Atomic local storage** — saves go through a temp file, so a power cut
  mid-save cannot leave a half-written khata. A damaged file is reported,
  never silently overwritten.
- **`--json` on every command** for scripting, and honest exit codes
  (0 ok, 1 usage, 2 data error).

## Install

Requires the .NET 8 SDK (or runtime for a published build).

```bash
git clone https://github.com/Subhanmalik138/csharp-baqidesk.git
cd csharp-baqidesk
dotnet build BaqiDesk.sln
dotnet run --project src/BaqiDesk.Cli -- demo
```

## Usage

```bash
# open a khata (name, phone, optional credit limit)
baqidesk add-customer "Ahmed Raza" 0300-1234567 20000

# record udhaar: customer 1, Rs 8,500, due in 30 days
baqidesk credit 1 8500 30 monthly rashan

# record a partial payment via JazzCash
baqidesk pay 1 3000 jazzcash

# who owes what, full statement, who is overdue
baqidesk list
baqidesk statement 1
baqidesk statement 1 ahmed-statement.txt
baqidesk overdue
baqidesk due-soon 7
baqidesk summary

# set the shop up once; reminders and due dates use it from then on
baqidesk settings --shop "Malik General Store" --due-days 15 --lang ur

# polite reminder text to paste into WhatsApp
baqidesk remind 1
baqidesk remind 1 --en

# month-end: what went out, what came back, who owes the most
baqidesk report 2026-12
baqidesk top 10

# check the file is consistent, keep a dated backup
baqidesk verify
baqidesk backup

# your data, out whenever you want it
baqidesk export khata.csv
```

The khata lives in `baqidesk.json` by default; use `--db shop.json` for a
different file (one per shop/branch). Add `--json` to any command for
machine-readable output.

Sample output:

```text
$ baqidesk summary
Customers: 3 (2 owing)
Total baqi (outstanding): Rs 14,400
  not due yet: Rs 4,200
  1-30 days overdue: Rs 4,700
  31-60 days overdue: Rs 5,500
  61-90 days overdue: Rs 0
  90+ days overdue: Rs 0
Advance held for customers: Rs 700
Collected this month: Rs 4,500
```

## FAQ

**Is my data uploaded anywhere?**
No. BaqiDesk has no network code at all. The khata is a local JSON file.

**Does it send WhatsApp messages?**
No — it writes the reminder text, you send it. Automated bulk messaging
gets numbers banned and annoys customers; a message from the shopkeeper's
own number works better.

**What if two customers have the same name?**
Each khata has its own ID and phone number. Duplicate phone numbers are
rejected, so one person cannot quietly end up with two khatas.

**Can I move to another tool later?**
Yes. `export` gives you every entry as CSV; `import` reads it back into an
empty khata.

**Can I see what falls due this week, before it is late?**
Yes — `due-soon` (default 7 days) lists unpaid udhaar by due date,
soonest first, with only the unpaid part of partly-paid sales.

**Is this accounting software?**
No. It tracks customer credit only — no stock, no billing, no tax. If you
need a full POS, use one; BaqiDesk is for shops whose only broken record
is the udhaar register.

## Honest limits

- Single-user, single-file: two computers cannot edit the same khata at
  the same time. Keep one master copy and back it up (the CSV export is a
  good backup).
- Amounts are in one currency (rupees in the examples); there is no
  multi-currency support.
- No PIN/password on the file yet — anyone with the computer can open it.
  Keep the file somewhere sensible.
- Reminders are text only; sending is manual by design.

## Development

```bash
dotnet build BaqiDesk.sln
dotnet test tests/BaqiDesk.Tests
```

62 xUnit tests cover balances, partial payments, advances, credit limits,
FIFO aging (including exact bucket boundaries), overdue and due-soon
detection, shareable statement text, shop
settings and v1-file upgrade, monthly reports, top debtors, integrity
audit, backup safety, JSON round-trip and damage handling, CSV
round-trip, reminder text, and paisa/leap-year edge cases.

Release notes: see [CHANGELOG.md](CHANGELOG.md). Current version:
`baqidesk version` → 1.0.0.

## License

MIT — see [LICENSE](LICENSE).
