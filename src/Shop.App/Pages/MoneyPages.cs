using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

public class CashBankPage : HubPage
{
    public CashBankPage() : base("Cash & Bank", "Cash in hand, petty cash, and bank / wallet balances.", new List<HubOption>
    {
        new("Cash in Hand", "Today's cash and day-end closing", () => new CashInHandPage()),
        new("Petty Cash", "Small daily expenses fund", () => new PettyCashPage()),
        new("Bank & Wallets", "HBL, Meezan, JazzCash, Easypaisa… (tap to see entries)", BankList),
        new("Transfer", "Cash ↔ bank, or between accounts", TransferForm),
    }, page =>
    {
        var acc = Accounts();
        page.AddView(Ui.H2("Balances"));
        page.AddView(Ui.Tiles(
            Ui.Stat("Cash in hand", Rs(acc.Where(a => a.Account.Kind == AccountKinds.Cash).Sum(a => a.Balance))),
            Ui.Stat("Petty cash", Rs(acc.Where(a => a.Account.Kind == AccountKinds.Petty).Sum(a => a.Balance))),
            Ui.Stat("Banks", Rs(acc.Where(a => a.Account.Kind == AccountKinds.Bank).Sum(a => a.Balance))),
            Ui.Stat("Wallets", Rs(acc.Where(a => a.Account.Kind == AccountKinds.Wallet).Sum(a => a.Balance)))));
    })
    { }

    public static Page BankList() => new ListPage("Bank & Wallets",
        () => BankAccounts().Select(a => new RowData(a.Account.Name, $"{a.Account.Kind} · {a.Account.Number}", Rs(a.Balance))
            { Open = () => new AccountPage(a.Account.Id) }),
        "+ Add Account", () => AccountForm(null),
        () => $"Total: {Rs(BankAccounts().Sum(a => a.Balance))}");

    public static Page AccountForm(Account? account)
    {
        var isNew = account == null;
        var a = account ?? new Account { Kind = AccountKinds.Bank };
        return new FormPage(isNew ? "Add Account" : "Edit Account", f =>
        {
            f.Text("name", "Account name", "e.g. HBL Current, JazzCash", value: a.Name);
            f.Choice("kind", "Type", new[] { AccountKinds.Bank, AccountKinds.Wallet }, a.Kind);
            f.Text("number", "Account / mobile number", value: a.Number);
            f.Text("balance", "Opening balance (Rs)", "0", Keyboard.Numeric, isNew ? null : a.OpeningBalance.ToString("0.##"));
        }, "Save account", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter the account name.";
            a.Name = f.Get("name");
            a.Kind = f.Get("kind");
            a.Number = f.Get("number");
            a.OpeningBalance = f.Money("balance");
            SaveAccount(a);
            return null;
        });
    }

    public static Page TransferForm()
    {
        var accounts = Accounts();
        var names = accounts.Select(a => $"{a.Account.Name} ({Rs(a.Balance)})").ToList();
        return new FormPage("Transfer", f =>
        {
            f.Choice("from", "From", names, 0);
            f.Choice("to", "To", names, Math.Min(1, names.Count - 1));
            f.Number("amount", "Amount (Rs)");
            f.Text("note", "Note (optional)");
        }, "Save transfer", f =>
        {
            var amt = f.Money("amount");
            if (amt <= 0) return "Please enter an amount.";
            if (f.Index("from") == f.Index("to")) return "From and To must be different.";
            Transfer(accounts[f.Index("from")].Account.Id, accounts[f.Index("to")].Account.Id, amt, f.Get("note"));
            return null;
        });
    }
}

/// <summary>Entries of one account (bank, wallet) for the last 30 days.</summary>
public class AccountPage : BasePage
{
    private readonly Guid _id;

    public AccountPage(Guid id) : base("Account") { _id = id; }

    protected override void Build()
    {
        var row = Accounts().FirstOrDefault(a => a.Account.Id == _id);
        if (row == null) { Add(Ui.Small("Account not found.")); return; }
        Title = row.Account.Name;
        Add(Ui.H1(row.Account.Name));
        Add(Ui.Card(new Label { Text = $"Balance: {Rs(row.Balance)}", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Brand, 16));
        Add(Ui.Secondary("Edit account", async (_, _) => await Go(CashBankPage.AccountForm(row.Account))));
        Add(Ui.H2("Last 30 days"));
        var entries = Entries(_id, DateTime.Today.AddDays(-30));
        if (entries.Count == 0) Add(Ui.Small("No entries."));
        foreach (var e in entries.AsEnumerable().Reverse())
            Add(Ui.Row(new RowData(e.Title, e.Date.ToString("d MMM, h:mm tt"), Rs(e.Amount))));
    }
}

public class CashInHandPage : BasePage
{
    public CashInHandPage() : base("Cash in Hand") { }

    protected override void Build()
    {
        var cash = CashAccount();
        var today = Entries(cash.Account.Id, DateTime.Today);
        var opening = cash.Balance - today.Sum(e => e.Amount);

        Add(Ui.H1("Cash in Hand"));
        Add(Ui.Small($"Today · {DateTime.Now:d MMMM yyyy}"));
        Add(Ui.Row(new RowData("Opening cash", "At the start of today", Rs(opening))));
        Add(Ui.Row(new RowData("Cash sales", $"{today.Count(e => e.Source == "Sale")} bills", Rs(today.Where(e => e.Source == "Sale").Sum(e => e.Amount)))));
        Add(Ui.Row(new RowData("Other cash in", "Udhaar received, transfers in", Rs(today.Where(e => e.Source != "Sale" && e.Amount > 0).Sum(e => e.Amount)))));
        Add(Ui.Row(new RowData("Cash paid out", $"{today.Count(e => e.Amount < 0)} entries", Rs(today.Where(e => e.Amount < 0).Sum(e => e.Amount)))));
        Add(Ui.Card(new Label { Text = $"Expected in drawer: {Rs(cash.Balance)}", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Brand, 16));

        Add(Ui.H2("Day-end closing"));
        var last = LastClosing();
        if (last != null)
            Add(Ui.Small($"Last closing {last.Date:d MMM yyyy}: counted {Rs(last.Counted)}, " +
                         (last.Difference == 0 ? "exact." : last.Difference > 0 ? $"excess {Rs(last.Difference)}." : $"short {Rs(-last.Difference)}.")));
        var counted = Ui.Input("Cash counted (Rs)", Keyboard.Numeric);
        var diff = Ui.Small("Enter the counted cash to see shortage or excess.");
        counted.TextChanged += (_, e) =>
        {
            var d = ParseMoney(e.NewTextValue) - cash.Balance;
            diff.Text = d == 0 ? "Exact — no difference." : d > 0 ? $"Excess {Rs(d)}" : $"Short {Rs(-d)}";
            diff.TextColor = d < 0 ? Ui.WarnInk : Ui.Brand;
        };
        Add(Ui.Field("Counted cash", counted));
        Add(diff);
        Add(Ui.Primary("Close day", async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(counted.Text)) { await Info("Enter the counted cash first."); return; }
            var c = CloseDay(ParseMoney(counted.Text));
            await Info(c.Difference == 0 ? "Day closed. Cash is exact." :
                c.Difference > 0 ? $"Day closed. Excess {Rs(c.Difference)} recorded." : $"Day closed. Short {Rs(-c.Difference)} recorded.");
            Stack.Children.Clear();
            Build();
        }));

        Add(Ui.H2("Today's entries"));
        if (today.Count == 0) Add(Ui.Small("No cash entries today."));
        foreach (var e in today.AsEnumerable().Reverse())
            Add(Ui.Row(new RowData(e.Title, e.Date.ToString("h:mm tt"), Rs(e.Amount))));
        Add(Ui.Secondary("+ Cash paid out", async (_, _) => await Go(new FormPage("Cash paid out", f =>
        {
            f.Text("title", "Paid for", "e.g. Delivery charges");
            f.Number("amount", "Amount (Rs)");
        }, "Save", f =>
        {
            var amt = f.Money("amount");
            if (amt <= 0) return "Please enter an amount.";
            CashPaidOut(f.Get("title").Length > 0 ? f.Get("title") : "Cash paid out", amt);
            return null;
        }))));
    }
}

public class PettyCashPage : BasePage
{
    public PettyCashPage() : base("Petty Cash") { }

    protected override void Build()
    {
        var petty = PettyAccount();
        Add(Ui.H1("Petty Cash"));
        Add(Ui.Card(new Label { Text = $"Balance: {Rs(petty.Balance)}", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Brand, 16));
        Add(Ui.TwoCol(
            Ui.Secondary("+ Top-up from cash", async (_, _) => await Go(new FormPage("Petty cash top-up", f =>
            {
                f.Number("amount", "Amount (Rs)");
            }, "Save", f =>
            {
                var amt = f.Money("amount");
                if (amt <= 0) return "Please enter an amount.";
                Transfer(CashAccount().Account.Id, petty.Account.Id, amt, "Petty cash top-up");
                return null;
            }))),
            Ui.Primary("− Spend", async (_, _) => await Go(new FormPage("Petty cash spend", f =>
            {
                f.Text("title", "Spent on", "e.g. Tea, rickshaw");
                f.Number("amount", "Amount (Rs)");
            }, "Save", f =>
            {
                var amt = f.Money("amount");
                if (amt <= 0) return "Please enter an amount.";
                AddExpense("Petty", f.Get("title"), amt, petty.Account.Id);
                return null;
            })))));
        Add(Ui.H2("Last 30 days"));
        var entries = Entries(petty.Account.Id, DateTime.Today.AddDays(-30));
        if (entries.Count == 0) Add(Ui.Small("No entries."));
        foreach (var e in entries.AsEnumerable().Reverse())
            Add(Ui.Row(new RowData(e.Title, e.Date.ToString("d MMM, h:mm tt"), Rs(e.Amount))));
    }
}

public class ExpensesPage : BasePage
{
    public ExpensesPage() : base("Expenses") { }

    protected override void Build()
    {
        var list = Expenses(DateTime.Today.AddDays(-29));
        Add(Ui.H1("Expenses"));
        Add(Ui.Small($"Last 30 days: {Rs(list.Sum(e => e.Amount))}"));
        Add(Ui.Primary("+ Add Expense", async (_, _) =>
        {
            var accounts = Accounts();
            await Go(new FormPage("Add Expense", f =>
            {
                f.Choice("type", "Type", new[] { "Rent", "Electricity bill", "Salaries", "Transport", "Repairs", "Internet / phone", "Other" });
                f.Text("note", "Note");
                f.Number("amount", "Amount (Rs)");
                f.Choice("from", "Paid from", accounts.Select(a => $"{a.Account.Name} ({Rs(a.Balance)})"));
            }, "Save expense", f =>
            {
                var amt = f.Money("amount");
                if (amt <= 0) return "Please enter an amount.";
                AddExpense(f.Get("type"), f.Get("note"), amt, accounts[Math.Max(0, f.Index("from"))].Account.Id);
                return null;
            }));
        }));
        if (list.Count == 0) Add(Ui.Small("No expenses in the last 30 days."));
        foreach (var e in list)
            Add(Ui.Row(new RowData(e.Title, e.Date.ToString("d MMM yyyy"), Rs(e.Amount))));
    }
}
