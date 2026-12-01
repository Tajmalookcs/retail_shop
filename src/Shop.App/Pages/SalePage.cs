using Shop.App.Preview;

namespace Shop.App.Pages;

/// <summary>Billing (POS): search products, build the cart, take cash or udhaar.</summary>
public class SalePage : BasePage
{
    private readonly Dictionary<PProduct, decimal> _cart = new();
    private string _search = "";
    private decimal _discount;

    public SalePage() : base("Sale (POS)") { }

    protected override double DesktopMaxWidth => 1400;

    protected override void Build()
    {
        Title = Store.SaleMenuTitle;

        // Left side: find products. Right side: the bill.
        var left = new VerticalStackLayout { Spacing = 12 };
        var right = new VerticalStackLayout { Spacing = 12 };

        left.Add(Ui.Small($"Bill {PeekBillNo()} · {DateTime.Now:h:mm tt}"));
        var search = Ui.Input("Search name or scan barcode");
        search.Text = _search;
        search.TextChanged += (_, e) => { _search = e.NewTextValue ?? ""; RefreshResults(); };
        left.Add(Ui.Card(search, padding: 6));
        left.Add(_results);
        RefreshResults();

        right.Add(Ui.H2("Cart"));
        right.Add(_cartView);
        right.Add(_totals);
        RefreshCart();

        var discount = Ui.Input("Discount (Rs)", Keyboard.Numeric);
        if (_discount > 0) discount.Text = _discount.ToString("0");
        discount.TextChanged += (_, e) => { _discount = Store.ParseMoney(e.NewTextValue); RefreshCart(); };
        right.Add(Ui.Field("Discount", discount));

        right.Add(Ui.TwoCol(
            Ui.Secondary("Udhaar", async (_, _) => await Checkout(udhaar: true)),
            Ui.Primary("Cash & Print", async (_, _) => await Checkout(udhaar: false))));
        right.Add(Ui.Secondary("Hold bill", async (_, _) => await Info("Hold bill: the cart is kept so you can serve another customer. (Preview)")));

        if (Ui.IsDesktop)
        {
            var grid = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(new GridLength(3, GridUnitType.Star)), new ColumnDefinition(new GridLength(2, GridUnitType.Star)) },
                ColumnSpacing = 24
            };
            grid.Add(left, 0, 0);
            grid.Add(Ui.Card(right, padding: 18), 1, 0);
            Add(grid);
        }
        else
        {
            Add(left);
            Add(right);
        }
        Add(Ui.PreviewNote());
    }

    private readonly VerticalStackLayout _results = new() { Spacing = 8 };
    private readonly VerticalStackLayout _cartView = new() { Spacing = 8 };
    private readonly VerticalStackLayout _totals = new() { Spacing = 4 };

    private static string PeekBillNo()
    {
        var last = Store.Bills.Select(b => b.No).OrderBy(n => n).LastOrDefault() ?? "A1-0000";
        int n = int.TryParse(last.Split('-').Last(), out var x) ? x : 0;
        return $"A1-{n + 1:0000}";
    }

    private void RefreshResults()
    {
        _results.Children.Clear();
        var q = _search.Trim();
        var list = Store.Products
            .Where(p => q.Length == 0 || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || p.Barcode.Contains(q))
            .Take(q.Length == 0 ? (Ui.IsDesktop ? 8 : 4) : 12);
        if (q.Length == 0) _results.Add(Ui.Small("Tap a product to add it"));
        foreach (var p in list)
        {
            var prod = p;
            _results.Add(Ui.Row(new RowData(p.Name, $"{p.Stock:0} in stock", Store.Rs(p.Price), "+ Add", false), () =>
            {
                _cart[prod] = _cart.TryGetValue(prod, out var qty) ? qty + 1 : 1;
                RefreshCart();
            }));
        }
    }

    private void RefreshCart()
    {
        _cartView.Children.Clear();
        if (_cart.Count == 0) _cartView.Add(Ui.Small("Cart is empty"));

        foreach (var (p, qty) in _cart.ToList())
        {
            var prod = p;
            var minus = new Button { Text = "−", WidthRequest = 44, HeightRequest = 44, BackgroundColor = Colors.White, TextColor = Ui.Ink, BorderColor = Ui.Line, BorderWidth = 1, CornerRadius = 10 };
            var plus = new Button { Text = "+", WidthRequest = 44, HeightRequest = 44, BackgroundColor = Colors.White, TextColor = Ui.Brand, BorderColor = Ui.Line, BorderWidth = 1, CornerRadius = 10 };
            minus.Clicked += (_, _) => { var n = _cart[prod] - 1; if (n <= 0) _cart.Remove(prod); else _cart[prod] = n; RefreshCart(); };
            plus.Clicked += (_, _) => { _cart[prod] += 1; RefreshCart(); };

            var info = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
            info.Add(new Label { Text = p.Name, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink });
            info.Add(Ui.Small($"{qty:0} × {Store.Rs(p.Price)}"));

            var grid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto), new ColumnDefinition(new GridLength(80))
                },
                ColumnSpacing = 6
            };
            grid.Add(info, 0, 0);
            grid.Add(minus, 1, 0);
            grid.Add(plus, 2, 0);
            grid.Add(new Label { Text = Store.Rs(p.Price * qty), FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.End, VerticalOptions = LayoutOptions.Center }, 3, 0);
            _cartView.Add(Ui.Card(grid, padding: 10));
        }

        _totals.Children.Clear();
        var count = _cart.Values.Sum();
        var total = Math.Max(0, Subtotal - _discount);
        _totals.Add(Ui.Small($"{count:0} items · Subtotal {Store.Rs(Subtotal)} · Discount {Store.Rs(_discount)}"));
        _totals.Add(new Label { Text = $"Total {Store.Rs(total)}", FontSize = 26, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink });
    }

    private decimal Subtotal => _cart.Sum(c => c.Key.Price * c.Value);

    private async Task Checkout(bool udhaar)
    {
        if (_cart.Count == 0)
        {
            await Info("Add at least one product first.");
            return;
        }

        string customer = "Walk-in";
        if (udhaar)
        {
            var names = Store.Customers.Select(c => c.Name).ToArray();
            var pick = await DisplayActionSheet("Udhaar for which customer?", "Cancel", null, names);
            if (pick == null || pick == "Cancel") return;
            customer = pick;
        }

        var total = Math.Max(0, Subtotal - _discount);
        var bill = new PBill
        {
            No = Store.NextBillNo(),
            Time = DateTime.Now,
            Customer = customer,
            Payment = udhaar ? "Udhaar" : "Cash",
            Items = (int)_cart.Values.Sum(),
            Subtotal = Subtotal,
            Discount = Math.Min(_discount, Subtotal),
            Amount = total,
            Profit = _cart.Sum(c => (c.Key.Price - c.Key.Cost) * c.Value) - _discount,
            Lines = _cart.Select(c => PLine.From(c.Key, c.Value)).ToList()
        };
        // With an FBR token set, the invoice is reported to FBR and gets its FBR invoice number.
        if (Store.FbrOn) bill.FbrInvoiceNo = Store.MakeFbrNumber(bill.Time);
        Store.Bills.Add(bill);
        foreach (var (p, qty) in _cart) p.Stock -= qty;
        if (udhaar) Store.Customers.First(c => c.Name == customer).Udhaar += total;

        _cart.Clear();
        _discount = 0;
        _search = "";
        Stack.Children.Clear();
        Build();
        // Show the invoice that would be printed.
        await Go(new InvoicePage(bill));
    }
}
