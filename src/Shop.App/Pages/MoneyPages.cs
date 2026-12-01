using Shop.App.Preview;

namespace Shop.App.Pages;

public class CashBankPage : HubPage
{
    public CashBankPage() : base("Cash & Bank", "Cash in hand, petty cash, and bank / wallet balances.", new List<HubOption>
    {
        new("Cash in Hand", "Today's cash and day-end closing", () => new CashInHandPage()),
        new("Petty Cash", "Small daily expenses fund", () => new PettyCashPage()),
        new("Bank & Wallets", "HBL, Meezan, JazzCash, Easypaisa…", BankList),
        new("Transfer", "Cash ↔ bank, or between accounts", TransferForm),
    }, page =>
    {
        page.AddView(Ui.H2("Balances"));
        page.AddView(Ui.TwoCol(
            Ui.Stat("Cash in hand", Store.Rs(Store.ExpectedCash)),
            Ui.Stat("Petty cash", Store.Rs(Store.PettyBalance)),
            Ui.Stat("Banks", Store.Rs(Store.Accounts.Where(a => a.Kind == "Bank").Sum(a => a.Balance))),
            Ui.Stat("Wallets", Store.Rs(Store.Accounts.Where(a => a.Kind == "Wallet").Sum(a => a.Balance)))));
    })
    { }

    public static Page BankList() => new ListPage("Bank & Wallets",
        () => Store.Accounts.Select(a => new RowData(a.Name, $"{a.Kind} · {a.Number}", Store.Rs(a.Balance))),
        "+ Add Account", () => new FormPage("Add Account", f =>
        {
            f.Text("name", "Account name", "e.g. UBL Savings");
            f.Choice("kind", "Type", new[] { "Bank", "Wallet" });
            f.Text("number", "Account / mobile number");
            f.Number("balance", "Opening balance (Rs)");
        }, "Save account", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter the account name.";
            Store.Accounts.Add(new PAccount { Name = f.Get("name"), Kind = f.Get("kind"), Number = f.Get("number"), Balance = f.Money("balance") });
            return null;
        }),
        () => $"Total: {Store.Rs(Store.Accounts.Sum(a => a.Balance))}");

    public static Page TransferForm()
    {
        var places = new[] { "Cash in hand", "Petty cash" }.Concat(Store.Accounts.Select(a => a.Name)).ToList();
        return new FormPage("Transfer", f =>
        {
            f.Choice("from", "From", places, 0);
            f.Choice("to", "To", places, 2);
            f.Number("amount", "Amount (Rs)");
        }, "Save transfer", f =>
        {
            var amt = f.Money("amount");
            if (amt <= 0) return "Please enter an amount.";
            if (f.Get("from") == f.Get("to")) return "From and To must be different.";
            Move(f.Get("from"), -amt);
            Move(f.Get("to"), amt);
            return null;
        });
    }

    private static void Move(string place, decimal amount)
    {
        switch (place)
        {
            case "Cash in hand":
                if (amount < 0) Store.CashOut.Add(new PEntry { Title = "Transfer out", Amount = -amount });
                else Store.CashReceived += amount;
                break;
            case "Petty cash":
                Store.Petty.Add(new PEntry { Title = amount > 0 ? "Top-up" : "Transfer out", Amount = amount });
                break;
            default:
                Store.Accounts.First(a => a.Name == place).Balance += amount;
                break;
        }
    }
}

public class CashInHandPage : BasePage
{
    public CashInHandPage() : base("Cash in Hand") { }

    protected override void Build()
    {
        Add(Ui.H1("Cash in Hand"));
        Add(Ui.Small($"Today · {DateTime.Now:d MMMM yyyy}"));
        Add(Ui.Row(new RowData("Opening cash", "Counted this morning", Store.Rs(Store.OpeningCash))));
        Add(Ui.Row(new RowData("Cash sales", $"{Store.Bills.Count(b => b.Payment == "Cash")} bills", Store.Rs(Store.CashSales))));
        Add(Ui.Row(new RowData("Cash received", "Udhaar payments, transfers in", Store.Rs(Store.CashReceived))));
        Add(Ui.Row(new RowData("Cash paid out", $"{Store.CashOut.Count} entries", Store.Rs(-Store.CashOut.Sum(c => c.Amount)))));
        Add(Ui.Card(new Label { Text = $"Expected in drawer: {Store.Rs(Store.ExpectedCash)}", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Primary, 16));

        Add(Ui.H2("Day-end closing"));
        var counted = Ui.Input("Cash counted (Rs)", Keyboard.Numeric);
        var diff = Ui.Small("Enter the counted cash to see shortage or excess.");
        counted.TextChanged += (_, e) =>
        {
            var d = Store.ParseMoney(e.NewTextValue) - Store.ExpectedCash;
            diff.Text = d == 0 ? "Exact — no difference." : d > 0 ? $"Excess {Store.Rs(d)}" : $"Short {Store.Rs(-d)}";
            diff.TextColor = d < 0 ? Ui.WarnInk : Ui.Primary;
        };
        Add(Ui.Field("Counted cash", counted));
        Add(diff);
        Add(Ui.Primary("Close day", async (_, _) => await Info("Day closed. Tomorrow's opening cash = counted cash. (Preview)")));

        Add(Ui.H2("Paid out today"));
        foreach (var c in Store.CashOut)
            Add(Ui.Row(new RowData(c.Title, c.Time.ToString("h:mm tt"), Store.Rs(-c.Amount))));
        Add(Ui.Secondary("+ Cash paid out", async (_, _) => await Go(new FormPage("Cash paid out", f =>
        {
            f.Text("title", "Paid for", "e.g. Delivery charges");
            f.Number("amount", "Amount (Rs)");
        }, "Save", f =>
        {
            if (f.Money("amount") <= 0) return "Please enter an amount.";
            Store.CashOut.Add(new PEntry { Title = f.Get("title"), Amount = f.Money("amount") });
            return null;
        }))));
    }
}

public class PettyCashPage : BasePage
{
    public PettyCashPage() : base("Petty Cash") { }

    protected override void Build()
    {
        Add(Ui.H1("Petty Cash"));
        Add(Ui.Card(new Label { Text = $"Balance: {Store.Rs(Store.PettyBalance)}", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Primary, 16));
        Add(Ui.TwoCol(
            Ui.Secondary("+ Top-up", async (_, _) => await Go(EntryForm("Petty cash top-up", true))),
            Ui.Primary("− Spend", async (_, _) => await Go(EntryForm("Petty cash spend", false)))));
        foreach (var p in Store.Petty.OrderByDescending(p => p.Time))
            Add(Ui.Row(new RowData(p.Title, p.Time.ToString("d MMM, h:mm tt"), Store.Rs(p.Amount))));
    }

    private static Page EntryForm(string title, bool topUp) => new FormPage(title, f =>
    {
        f.Text("title", topUp ? "Note" : "Spent on", topUp ? "Top-up from main cash" : "e.g. Tea, rickshaw");
        f.Number("amount", "Amount (Rs)");
    }, "Save", f =>
    {
        var amt = f.Money("amount");
        if (amt <= 0) return "Please enter an amount.";
        Store.Petty.Add(new PEntry { Title = f.Get("title").Length > 0 ? f.Get("title") : (topUp ? "Top-up" : "Spend"), Amount = topUp ? amt : -amt });
        if (topUp) Store.CashOut.Add(new PEntry { Title = "To petty cash", Amount = amt });
        return null;
    });
}

public class ExpensesPage : BasePage
{
    public ExpensesPage() : base("Expenses") { }

    protected override void Build()
    {
        Add(Ui.H1("Expenses"));
        Add(Ui.Small($"This month: {Store.Rs(Store.Expenses.Where(e => e.Time.Month == DateTime.Now.Month).Sum(e => e.Amount))}"));
        Add(Ui.Primary("+ Add Expense", async (_, _) => await Go(new FormPage("Add Expense", f =>
        {
            f.Choice("type", "Type", new[] { "Rent", "Electricity bill", "Salaries", "Transport", "Repairs", "Other" });
            f.Text("note", "Note");
            f.Number("amount", "Amount (Rs)");
            f.Choice("from", "Paid from", new[] { "Cash in hand", "Petty cash" }.Concat(Store.Accounts.Select(a => a.Name)));
        }, "Save expense", f =>
        {
            var amt = f.Money("amount");
            if (amt <= 0) return "Please enter an amount.";
            var title = f.Get("note").Length > 0 ? $"{f.Get("type")} – {f.Get("note")}" : f.Get("type");
            Store.Expenses.Add(new PEntry { Title = title, Amount = amt });
            var from = f.Get("from");
            if (from == "Cash in hand") Store.CashOut.Add(new PEntry { Title = title, Amount = amt });
            else if (from == "Petty cash") Store.Petty.Add(new PEntry { Title = title, Amount = -amt });
            else Store.Accounts.First(a => a.Name == from).Balance -= amt;
            return null;
        }))));
        foreach (var e in Store.Expenses.OrderByDescending(e => e.Time))
            Add(Ui.Row(new RowData(e.Title, e.Time.ToString("d MMM yyyy"), Store.Rs(e.Amount))));
    }
}

public class ReportsPage : BasePage
{
    private string _period = "Today";

    public ReportsPage() : base("Reports") { }

    protected override void Build()
    {
        Add(Ui.H1("Reports"));

        var periods = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 6 };
        var names = new[] { "Today", "Week", "Month" };
        for (int i = 0; i < 3; i++)
        {
            var name = names[i];
            var b = new Button
            {
                Text = name, CornerRadius = 10, HeightRequest = 42,
                BackgroundColor = name == _period ? Ui.Primary : Colors.White,
                TextColor = name == _period ? Colors.White : Ui.Ink,
                BorderColor = Ui.Line, BorderWidth = 1
            };
            b.Clicked += (_, _) => { _period = name; Stack.Children.Clear(); Build(); };
            periods.Add(b, i, 0);
        }
        Add(periods);

        // Today uses live preview data; week/month use sample multipliers until the database exists.
        decimal m = _period == "Today" ? 1 : _period == "Week" ? 6.5m : 26m;
        Add(Ui.TwoCol(
            Ui.Stat("Sales", Store.Rs(Store.TodaySales * m)),
            Ui.Stat("Profit", Store.Rs(Store.TodayProfit * m)),
            Ui.Stat("Bills", ((int)(Store.TodayBills * m)).ToString()),
            Ui.Stat("Expenses", Store.Rs(_period == "Month" ? Store.Expenses.Sum(e => e.Amount) : 0))));

        Add(Ui.H2("Daily sales (last 7 days)"));
        var vals = new[] { 38, 44, 41, 52, 47, 61, 48 };
        var chart = new Grid { HeightRequest = 150, ColumnSpacing = 10 };
        for (int i = 0; i < vals.Length; i++)
        {
            chart.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var col = new VerticalStackLayout { VerticalOptions = LayoutOptions.End, Spacing = 4 };
            col.Add(new BoxView { HeightRequest = vals[i] * 2, Color = i == 6 ? Ui.Primary : Color.FromArgb("#9CC9B6"), CornerRadius = new CornerRadius(4, 4, 0, 0) });
            col.Add(new Label { Text = DateTime.Today.AddDays(i - 6).ToString("ddd"), FontSize = 11, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
            chart.Add(col, i, 0);
        }
        Add(Ui.Card(chart));

        Add(Ui.H2("Report list"));
        foreach (var r in new[] { "Sales report", "Profit report", "Stock report", "Udhaar report", "Expense report", "Cash book", "Bank statement" })
        {
            var name = r;
            Add(Ui.Row(new RowData(name, "PDF or Excel", "›"), () => Info($"{name}: will export as PDF / Excel in the full version.")));
        }
        Add(Ui.PreviewNote());
    }
}
