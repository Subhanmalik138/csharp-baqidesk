# Examples

Run the built-in sample shop (nothing is saved):

```bash
dotnet run --project src/BaqiDesk.Cli -- demo
dotnet run --project src/BaqiDesk.Cli -- demo --json
```

A first day with a real khata:

```bash
baqidesk add-customer "Ahmed Raza" 0300-1234567 20000
baqidesk add-customer "Fatima Bibi" 0321-7654321 10000
baqidesk credit 1 8500 30 monthly rashan
baqidesk credit 2 6700 30 school uniform
baqidesk pay 1 3000 cash
baqidesk pay 2 2000 jazzcash
baqidesk list
baqidesk statement 1 ahmed-statement.txt
baqidesk overdue
baqidesk due-soon 7
baqidesk remind 1 Malik General Store
baqidesk export khata-backup.csv
```

Month-end routine:

```bash
baqidesk settings --shop "Malik General Store" --due-days 15
baqidesk report
baqidesk top 10
baqidesk verify
baqidesk backup
```
