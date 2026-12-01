using Shop.App.Preview;

namespace Shop.App.Pages;

public class CustomersPage : HubPage
{
    public CustomersPage() : base("Customers & Udhaar", "Customers, their udhaar (credit) and payments.", new List<HubOption>
    {
        new("Add Customer", "Name, phone, address, opening udhaar", AddCustomerForm),
        new("Customer List", "All customers with udhaar balance", CustomerList),
        new("Receive Payment", "Customer pays back udhaar", ReceiveForm),
    }, page =>
    {
        page.AddView(Ui.H2("Udhaar summary"));
        page.AddView(Ui.Tiles(
            Ui.Stat("Total to receive", Store.Rs(Store.Customers.Sum(c => c.Udhaar))),
            Ui.Stat("Customers with udhaar", Store.Customers.Count(c => c.Udhaar > 0).ToString())));
    })
    { }

    public static Page AddCustomerForm() => new FormPage("Add Customer", f =>
    {
        f.Text("name", "Customer name");
        f.Text("phone", "Phone", "03xx-xxxxxxx", Keyboard.Telephone);
        f.Text("address", "Address");
        f.Number("udhaar", "Opening udhaar (Rs)");
        f.Section("FBR details (optional)");
        f.Choice("buyertype", "Buyer type", new[] { "Unregistered", "Registered" });
        f.Text("ntn", "NTN or CNIC", "7 or 13 digits", Keyboard.Numeric);
        f.Choice("province", "Province", FbrInfo.Provinces);
    }, "Save customer", f =>
    {
        if (f.Get("name").Length == 0) return "Please enter the customer name.";
        if (f.Get("buyertype") == "Registered" && f.Get("ntn").Length is not (7 or 13))
            return "A registered buyer needs a 7-digit NTN or 13-digit CNIC.";
        Store.Customers.Add(new PCustomer
        {
            Name = f.Get("name"), Phone = f.Get("phone"), Address = f.Get("address"), Udhaar = f.Money("udhaar"),
            BuyerType = f.Get("buyertype"), NtnCnic = f.Get("ntn"), Province = f.Get("province")
        });
        return null;
    });

    public static Page CustomerList() => new ListPage("Customer List",
        () => Store.Customers.OrderByDescending(c => c.Udhaar).Select(c =>
            new RowData(c.Name, c.NtnCnic.Length > 0 ? $"{c.Phone} · {c.BuyerType} · {c.NtnCnic}" : c.Phone, Store.Rs(c.Udhaar), c.Udhaar > 0 ? "Udhaar" : "Clear", c.Udhaar > 0)),
        "+ Add Customer", AddCustomerForm,
        () => $"{Store.Customers.Count} customers");

    public static Page ReceiveForm() => new FormPage("Receive Payment", f =>
    {
        f.Choice("customer", "Customer", Store.Customers.Where(c => c.Udhaar > 0).Select(c => $"{c.Name}"));
        f.Number("amount", "Amount received (Rs)");
        f.Choice("into", "Received in", new[] { "Cash in hand" }.Concat(Store.Accounts.Select(a => a.Name)));
    }, "Save payment", f =>
    {
        var c = Store.Customers.FirstOrDefault(x => x.Name == f.Get("customer"));
        var amt = f.Money("amount");
        if (c == null || amt <= 0) return "Choose a customer and enter amount.";
        c.Udhaar -= amt;
        if (f.Get("into") == "Cash in hand") Store.CashReceived += amt;
        else Store.Accounts.First(a => a.Name == f.Get("into")).Balance += amt;
        return null;
    });
}

public class EmployeesPage : BasePage
{
    public EmployeesPage() : base("Employees") { }

    protected override void Build()
    {
        Add(Ui.H1("Employees"));
        Add(Ui.Small("Staff and their login role. Cashiers only see billing."));
        Add(Ui.Primary("+ Add Employee", async (_, _) => await Go(new FormPage("Add Employee", f =>
        {
            f.Text("name", "Name");
            f.Choice("role", "Role", new[] { "Cashier", "Helper", "Manager" });
            f.Text("phone", "Phone", "03xx-xxxxxxx", Keyboard.Telephone);
        }, "Save employee", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter a name.";
            Store.Employees.Add(new PEmployee { Name = f.Get("name"), Role = f.Get("role"), Phone = f.Get("phone") });
            return null;
        }))));
        foreach (var e in Store.Employees)
            Add(Ui.Row(new RowData(e.Name, e.Phone, "", e.Role, false)));
    }
}
