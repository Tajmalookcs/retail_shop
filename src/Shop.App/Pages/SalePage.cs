using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

/// <summary>Billing (POS): search or scan products, build the cart, take cash / udhaar / bank.</summary>
public class SalePage : BasePage
{
    private class CartItem
    {
        public Product Product = null!;
        public decimal Qty;
    }

    // Held bills stay while the app is open.
    private static readonly List<List<CartItem>> Held = new();

    private List<CartItem> _cart = new();
    private List<ProductRow> _products = new();
    private string _search = "";
    private decimal _discount;

    // Re-created on every Build: on Windows a view can't be placed in a new layout while the old one still holds it.
    private VerticalStackLayout _results = new();
    private VerticalStackLayout _cartView = new();
    private VerticalStackLayout _totals = new();

    public SalePage() : base("Sale (POS)") { }

    protected override double DesktopMaxWidth => 1400;

    protected override void Build()
    {
        Title = AppSettings.SaleMenuTitle;
        _products = Products(activeOnly: true);
        _results = new VerticalStackLayout { Spacing = 8 };
        _cartView = new VerticalStackLayout { Spacing = 8 };
        _totals = new VerticalStackLayout { Spacing = 4 };

        var left = new VerticalStackLayout { Spacing = 12 };
        var right = new VerticalStackLayout { Spacing = 12 };

        left.Add(Ui.Small($"Bill {AppSettings.PeekInvoiceNo()} · {DateTime.Now:h:mm tt}"));
        var search = Ui.Input("Search name or scan barcode");
        search.Text = _search;
        search.TextChanged += (_, e) => { _search = e.NewTextValue ?? ""; RefreshResults(); };
        // A barcode scanner types the code and presses Enter: add the exact match straight away.
        search.Completed += (_, _) =>
        {
            var exact = _products.FirstOrDefault(p => !string.IsNullOrEmpty(p.Product.Barcode) && p.Product.Barcode == _search.Trim());
            if (exact != null)
            {
                AddToCart(exact.Product);
                search.Text = "";
            }
        };
        left.Add(Ui.Card(search, padding: 6));
        left.Add(_results);
        RefreshResults();

        right.Add(Ui.H2("Cart"));
        right.Add(_cartView);
        right.Add(_totals);
        RefreshCart();

        var discount = Ui.Input("Discount (Rs)", Keyboard.Numeric);
        if (_discount > 0) discount.Text = _discount.ToString("0");
        discount.TextChanged += (_, e) => { _discount = ParseMoney(e.NewTextValue); RefreshCart(); };
        right.Add(Ui.Field("Discount", discount));

        right.Add(Ui.TwoCol(
            Ui.Secondary("Udhaar", async (_, _) => await Checkout(PaymentKinds.Udhaar)),
            Ui.Primary("Cash & Print", async (_, _) => await Checkout(PaymentKinds.Cash))));
        right.Add(Ui.TwoCol(
            Ui.Secondary("Bank / Wallet", async (_, _) => await Checkout(PaymentKinds.Account)),
            Ui.Secondary("Hold bill", async (_, _) => await HoldBill())));
        if (Held.Count > 0)
            right.Add(Ui.Secondary($"Resume held bill ({Held.Count})", async (_, _) => await ResumeBill()));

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
    }

    private void RefreshResults()
    {
        _results.Children.Clear();
        if (_products.Count == 0)
        {
            _results.Add(Ui.Small("No products yet. Add them under Products."));
            return;
        }

        var q = _search.Trim();
        var list = _products
            .Where(p => q.Length == 0
                        || p.Product.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || (p.Product.Barcode ?? "").Contains(q))
            .Take(q.Length == 0 ? (Ui.IsDesktop ? 10 : 5) : 15);
        if (q.Length == 0) _results.Add(Ui.Small("Tap a product to add it"));
        foreach (var p in list)
        {
            var prod = p.Product;
            _results.Add(Ui.Row(new RowData(prod.Name, $"{p.Stock:0.##} in stock", Rs(prod.SalePrice), "+ Add", p.Stock <= 0),
                () => AddToCart(prod)));
        }
    }

    private void AddToCart(Product p)
    {
        var line = _cart.FirstOrDefault(c => c.Product.Id == p.Id);
        if (line == null) _cart.Add(new CartItem { Product = p, Qty = 1 });
        else line.Qty += 1;
        RefreshCart();
    }

    private decimal Subtotal => _cart.Sum(c => c.Product.SalePrice * c.Qty);

    private void RefreshCart()
    {
        _cartView.Children.Clear();
        if (_cart.Count == 0) _cartView.Add(Ui.Small("Cart is empty"));

        foreach (var line in _cart.ToList())
        {
            var l = line;
            var minus = new Button { Text = "−", WidthRequest = 44, HeightRequest = 44, BackgroundColor = Colors.White, TextColor = Ui.Ink, BorderColor = Ui.Line, BorderWidth = 1, CornerRadius = 10 };
            var plus = new Button { Text = "+", WidthRequest = 44, HeightRequest = 44, BackgroundColor = Colors.White, TextColor = Ui.Brand, BorderColor = Ui.Line, BorderWidth = 1, CornerRadius = 10 };
            minus.Clicked += (_, _) => { l.Qty -= 1; if (l.Qty <= 0) _cart.Remove(l); RefreshCart(); };
            plus.Clicked += (_, _) => { l.Qty += 1; RefreshCart(); };

            var info = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
            info.Add(new Label { Text = l.Product.Name, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink });
            info.Add(Ui.Small($"{l.Qty:0.##} × {Rs(l.Product.SalePrice)}"));
            var tapQty = new TapGestureRecognizer();
            tapQty.Tapped += async (_, _) =>
            {
                var text = await DisplayPromptAsync(l.Product.Name, "Quantity", "OK", "Cancel", initialValue: l.Qty.ToString("0.##"), keyboard: Keyboard.Numeric);
                if (text == null) return;
                var q = ParseMoney(text);
                if (q <= 0) _cart.Remove(l); else l.Qty = q;
                RefreshCart();
            };
            info.GestureRecognizers.Add(tapQty);

            var grid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto), new ColumnDefinition(new GridLength(90))
                },
                ColumnSpacing = 6
            };
            grid.Add(info, 0, 0);
            grid.Add(minus, 1, 0);
            grid.Add(plus, 2, 0);
            grid.Add(new Label { Text = Rs(l.Product.SalePrice * l.Qty), FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.End, VerticalOptions = LayoutOptions.Center }, 3, 0);
            _cartView.Add(Ui.Card(grid, padding: 10));
        }

        _totals.Children.Clear();
        var total = Math.Max(0, Subtotal - _discount);
        _totals.Add(Ui.Small($"{_cart.Sum(c => c.Qty):0.##} items · Subtotal {Rs(Subtotal)} · Discount {Rs(_discount)}"));
        _totals.Add(new Label { Text = $"Total {Rs(total)}", FontSize = 26, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink });
    }

    private async Task HoldBill()
    {
        if (_cart.Count == 0) { await Info("The cart is empty."); return; }
        Held.Add(_cart);
        _cart = new();
        _discount = 0;
        Rebuild();
    }

    private async Task ResumeBill()
    {
        var names = Held.Select((h, i) => $"{i + 1}. {h.Count} items · {Rs(h.Sum(c => c.Product.SalePrice * c.Qty))}").ToArray();
        var pick = await DisplayActionSheet("Resume which bill?", "Cancel", null, names);
        var index = Array.IndexOf(names, pick);
        if (index < 0) return;
        if (_cart.Count > 0) Held.Add(_cart);
        _cart = Held[index];
        Held.RemoveAt(index);
        Rebuild();
    }

    private void Rebuild()
    {
        Stack.Children.Clear();
        Build();
    }

    private async Task Checkout(string paymentKind)
    {
        if (_cart.Count == 0) { await Info("Add at least one product first."); return; }

        Guid? customerId = null, accountId = null;
        if (paymentKind == PaymentKinds.Udhaar)
        {
            var customers = Customers();
            if (customers.Count == 0) { await Info("Add a customer first (Customers & Udhaar)."); return; }
            var names = customers.Select(c => c.Customer.Name).ToArray();
            var pick = await DisplayActionSheet("Udhaar for which customer?", "Cancel", null, names);
            var i = Array.IndexOf(names, pick);
            if (i < 0) return;
            customerId = customers[i].Customer.Id;
        }
        else if (paymentKind == PaymentKinds.Account)
        {
            var banks = BankAccounts();
            if (banks.Count == 0) { await Info("Add a bank or wallet first (Cash & Bank → Bank & Wallets)."); return; }
            var names = banks.Select(a => a.Account.Name).ToArray();
            var pick = await DisplayActionSheet("Paid into which account?", "Cancel", null, names);
            var i = Array.IndexOf(names, pick);
            if (i < 0) return;
            accountId = banks[i].Account.Id;
        }

        Sale sale;
        try
        {
            sale = CompleteSale(_cart.Select(c => new CartLine(c.Product, c.Qty)).ToList(), _discount, paymentKind, customerId, accountId);
        }
        catch (Exception ex)
        {
            await Info(ex.Message);
            return;
        }

        _cart = new();
        _discount = 0;
        _search = "";
        if (AppSettings.PrintAfterSale && Export.ReceiptPrinter.IsSet)
        {
            var saved = GetSale(sale.Id);
            if (saved != null) await InvoicePage.PrintReceipt(this, saved);
        }
        await Go(new InvoicePage(sale.Id));
    }
}
