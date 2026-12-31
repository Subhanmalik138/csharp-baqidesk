# Changelog

## 1.0.0 — 2026-12-31

First release. BaqiDesk is an offline udhaar/khata tracker for small
shops: one JSON file on your own computer, no account, no cloud.

### Added

- Customer khatas with stable IDs; duplicate phone numbers rejected.
- Credit sales with due dates and credit limits (over-limit sales are
  flagged, still recorded).
- Partial payments and advances, with payment method on every payment
  (cash, JazzCash, Easypaisa, bank).
- FIFO aging report, overdue list, and a due-soon list for the coming
  days so collection starts before money goes overdue.
- WhatsApp-ready reminder text in Roman Urdu or English — BaqiDesk
  writes the text, the shopkeeper sends it.
- Shareable plain-text customer statement (`statement <id> file.txt`)
  for printing or pasting into a chat.
- Monthly report (udhaar given vs collected, split by payment method)
  and top-debtors list.
- Shop settings saved in the khata file (shop name, default due days,
  reminder language); older files upgrade on the next save.
- Integrity check (`verify`) and timestamped, never-overwriting
  backups (`backup`).
- CSV export/import (import is all-or-nothing), `--json` on every
  command, honest exit codes (0 ok, 1 usage, 2 data error), and a
  `version` command.
- Atomic local storage: a power cut mid-save cannot leave a
  half-written khata, and a damaged file is reported, never silently
  overwritten.

62 xUnit tests cover balances, partial payments, advances, credit
limits, FIFO aging boundaries, overdue and due-soon detection, shop
settings and file upgrade, monthly reports, top debtors, integrity
audit, backup safety, JSON/CSV round-trips, reminder and statement
text, and paisa/leap-year edge cases.
