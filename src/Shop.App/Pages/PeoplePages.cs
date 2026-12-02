using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

public class CustomersPage : HubPage
{
    public CustomersPage() : base("Customers & Udhaar", "Customers, their udhaar (credit) and payments.", new List<HubOption>
    {
        new("Add Customer", "Name, phone, address, opening udhaar, FBR details", () => CustomerForm(null)),
        new("Customer List", "All customers with udhaar balance (tap to edit)", CustomerList),
        new("Receive Payment", "Customer pays back udhaar", ReceiveForm),
    }, page =>
    {
        var rows = Customers();
        page.AddView(Ui.H2("Udhaar summary"));
        page.AddView(Ui.Tiles(
            Ui.Stat("Total to receive", Rs(rows.Sum(c => Math.Max(0, c.Balance)))),
            Ui.Stat("Customers with udhaar", rows.Count(c => c.Balance > 0).ToString())));
    })
    { }

    public static Page CustomerForm(Customer? customer)
    {
        var isNew = customer == null;
        var c = customer ?? new Customer();
        return new FormPage(isNew ? "Add Customer" : "Edit Customer", f =>
        {
            f.Text("name", "Customer name", value: c.Name);
            f.Text("phone", "Phone", "03xx-xxxxxxx", Keyboard.Telephone, c.Phone);
            f.Text("address", "Address", value: c.Address);
            f.Text("udhaar", "Opening udhaar (Rs)", "0", Keyboard.Numeric, isNew ? null : c.OpeningBalance.ToString("0.##"));
            f.Section("FBR details (optional)");
            f.Choice("buyertype", "Buyer type", new[] { "Unregistered", "Registered" }, c.BuyerType);
            f.Text("ntn", "NTN or CNIC", "7 or 13 digits", Keyboard.Numeric, c.NtnCnic);
            f.Choice("province", "Province", FbrLists.Provinces, c.Province);
        }, "Save customer", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter the customer name.";
            var ntn = f.Get("ntn");
            if (f.Get("buyertype") == "Registered" && ntn.Length is not (7 or 13))
                return "A registered buyer needs a 7-digit NTN or 13-digit CNIC.";
            c.Name = f.Get("name");
            c.Phone = f.Get("phone");
            c.Address = f.Get("address");
            c.OpeningBalance = f.Money("udhaar");
            c.BuyerType = f.Get("buyertype");
            c.NtnCnic = ntn.Length > 0 ? ntn : null;
            c.Province = f.Get("province");
            SaveCustomer(c);
            return null;
        }, isNew || !Auth.IsAdmin ? null : () => { DeleteCustomer(c.Id); return null; });
    }

    public static Page CustomerList() => new ListPage("Customer List",
        () => Customers().OrderByDescending(r => r.Balance).Select(r => new RowData(r.Customer.Name,
                string.Join(" · ", new[] { r.Customer.Phone, r.Customer.BuyerType == "Registered" ? $"Registered {r.Customer.NtnCnic}" : null }.Where(x => !string.IsNullOrEmpty(x))),
                Rs(r.Balance), r.Balance > 0 ? "Udhaar" : "Clear", r.Balance > 0)
            { Open = () => CustomerForm(r.Customer) }),
        "+ Add Customer", () => CustomerForm(null),
        () => $"{Customers().Count} customers");

    public static Page ReceiveForm()
    {
        var customers = Customers().Where(c => c.Balance > 0).ToList();
        var accounts = Accounts();
        return new FormPage("Receive Payment", f =>
        {
            if (customers.Count == 0) f.Note("No customer has udhaar right now.");
            f.Choice("customer", "Customer", customers.Select(c => $"{c.Customer.Name} (owes {Rs(c.Balance)})"));
            f.Number("amount", "Amount received (Rs)");
            f.Choice("into", "Received in", accounts.Select(a => a.Account.Name));
        }, "Save payment", f =>
        {
            if (f.Index("customer") < 0) return "No customer selected.";
            var amt = f.Money("amount");
            if (amt <= 0) return "Please enter the amount.";
            ReceivePayment(customers[f.Index("customer")].Customer.Id, amt, accounts[Math.Max(0, f.Index("into"))].Account.Id);
            return null;
        });
    }
}

public class EmployeesPage : BasePage
{
    public EmployeesPage() : base("Employees") { }

    protected override void Build()
    {
        Add(Ui.H1("Employees"));
        Add(Ui.Small("Staff and their role. (Logins come in step 6.)"));
        Add(Ui.Primary("+ Add Employee", async (_, _) => await Go(EmployeeForm(null))));
        var list = ShopService.Employees();
        if (list.Count == 0) Add(Ui.Small("No employees yet."));
        foreach (var e in list)
        {
            var emp = e;
            Add(Ui.Row(new RowData(e.Name, e.Phone ?? "", "", e.Role, false), () => Go(EmployeeForm(emp))));
        }
    }

    private static Page EmployeeForm(Employee? employee)
    {
        var isNew = employee == null;
        var e = employee ?? new Employee();
        return new FormPage(isNew ? "Add Employee" : "Edit Employee", f =>
        {
            f.Text("name", "Name", value: e.Name);
            f.Choice("role", "Role", new[] { "Cashier", "Helper", "Manager" }, e.Role);
            f.Text("phone", "Phone", "03xx-xxxxxxx", Keyboard.Telephone, e.Phone);
        }, "Save employee", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter a name.";
            e.Name = f.Get("name");
            e.Role = f.Get("role");
            e.Phone = f.Get("phone");
            SaveEmployee(e);
            return null;
        }, isNew ? null : () => { DeleteEmployee(e.Id); return null; });
    }
}
