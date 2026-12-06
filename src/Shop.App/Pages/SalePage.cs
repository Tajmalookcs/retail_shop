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
    private VerticalStackLayout _notice = new();
    private Entry? _searchBox;
    private Label _cartTitle = new();
    private Button? _payButton;
    private string _payKind = PaymentKinds.Cash;
    private string? _pendingNotFound; // camera scan of an unknown code, shown after the page rebuilds

    public SalePage() : base("Sale (POS)") { }

    protected override double DesktopMaxWidth => 1400;

    protected override void Build()
    {
        Title = AppSettings.SaleMenuTitle;
        _products = Products(activeOnly: true);
        _results = new VerticalStackLayout { Spacing = 8 };
        _cartView = new VerticalStackLayout { Spacing = 0 };
        _totals = new VerticalStackLayout { Spacing = 2 };

        var left = new VerticalStackLayout { Spacing = 10 };
        var right = new VerticalStackLayout { Spacing = 8 };

        left.Add(new Label { Text = $"Bill {AppSettings.PeekInvoiceNo()} · {DateTime.Now:h:mm tt}", FontSize = 12, TextColor = Ui.Muted, Margin = new Thickness(6, 0, 0, 0) });

        // Search pill (cyan edge)
        var search = Ui.Input("Search name or scan barcode");
        _searchBox = search;
        search.Text = _search;
        search.TextChanged += (_, e) => { _search = e.NewTextValue ?? ""; _pendingNotFound = null; _notice.Children.Clear(); RefreshResults(); };
        // Enter (or a barcode scanner, which types the code and presses Enter) adds the item.
        search.Completed += (_, _) => OnEnter();
        // Phone: camera button in the search pill (keeps scanning, each scan adds the item).
        var camera = CameraScanner.Available ? CameraScanner.Button(ScanWithCamera) : null;
        left.Add(Ui.SearchBox(search, accent: true, trailing: camera));
        _notice = new VerticalStackLayout { Spacing = 6 };
        left.Add(_notice);
        // Kept until the cashier types, scans or adds something (the page can rebuild more than once).
        if (_pendingNotFound is string unknown) ShowNotFound($"Barcode {unknown} not found.", unknown);
        left.Add(_results);
        RefreshResults();

        // Cart card
        _cartTitle = new Label { FontFamily = Ui.FontStrong, FontSize = 16, TextColor = Ui.Ink, Margin = new Thickness(4, 0, 0, 2) };
        right.Add(_cartTitle);
        right.Add(_cartView);

        var discount = Ui.Input("0", Keyboard.Numeric);
        if (_discount > 0) discount.Text = _discount.ToString("0");
        discount.TextChanged += (_, e) => { _discount = ParseMoney(e.NewTextValue); RefreshCart(); };
        var discountRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(120)) }, ColumnSpacing = 10, Margin = new Thickness(0, 4, 0, 0) };
        discountRow.Add(new Label { Text = "Discount (Rs)", FontSize = 13, TextColor = Ui.Muted, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(4, 0, 0, 0) }, 0, 0);
        var discountBox = Ui.Well(discount);
        discount.HorizontalTextAlignment = TextAlignment.End;
        discountRow.Add(discountBox, 1, 0);
        right.Add(discountRow);
        right.Add(_totals);

        // Payment type (pills) + one Pay button with the total
        right.Add(PayChoiceGrid());
        _payButton = Ui.Primary("Pay", async (_, _) => await Checkout(_payKind));
        _payButton.HeightRequest = 48;
        _payButton.CornerRadius = 24;
        _payButton.FontSize = 17;
        right.Add(_payButton);

        var more = new HorizontalStackLayout { Spacing = 8 };
        var hold = Ui.Pill("Hold bill", async (_, _) => await HoldBill(), primary: false);
        more.Add(hold);
        if (Held.Count > 0)
            more.Add(Ui.Pill($"Resume held ({Held.Count})", async (_, _) => await ResumeBill(), primary: false));
        right.Add(more);
        RefreshCart();

        var cartCard = Ui.Card(right, null, new Thickness(16, 14));
        if (Ui.IsDesktop)
        {
            var grid = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(new GridLength(3, GridUnitType.Star)), new ColumnDefinition(new GridLength(2, GridUnitType.Star)) },
                ColumnSpacing = 16
            };
            grid.Add(left, 0, 0);
            grid.Add(cartCard, 1, 0);
            Add(grid);
        }
        else
        {
            Add(left);
            Add(cartCard);
        }
    }

    /// <summary>Cash / Udhaar / Bank pills; the chosen one is white.</summary>
    private Grid PayChoiceGrid()
    {
        var g = new Grid { ColumnSpacing = 6 };
        // Phone: shorter label and smaller text so "Bank/Wallet" fits inside its pill.
        var kinds = new[] { (PaymentKinds.Cash, "Cash"), (PaymentKinds.Udhaar, "Udhaar"), (PaymentKinds.Account, Ui.IsDesktop ? "Bank / Wallet" : "Bank/Wallet") };
        for (int i = 0; i < kinds.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var (kind, text) = kinds[i];
            bool on = _payKind == kind;
            var pill = new Border
            {
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
                Stroke = on ? Colors.White : Ui.WellStroke,
                StrokeThickness = 1,
                BackgroundColor = on ? Colors.White : Colors.Transparent,
                HeightRequest = 36,
                Content = new HorizontalStackLayout
                {
                    Spacing = Ui.IsDesktop ? 6 : 4, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        Ui.Dot(Ui.PayColor(kind)),
                        new Label { Text = text, FontSize = Ui.IsDesktop ? 13 : 12, MaxLines = 1, FontFamily = on ? Ui.FontStrong : Ui.Font, TextColor = on ? Ui.Ink : Ui.Muted, VerticalOptions = LayoutOptions.Center }
                    }
                }
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => { _payKind = kind; Rebuild(); };
            pill.GestureRecognizers.Add(tap);
            g.Add(pill, i, 0);
        }
        return g;
    }

    /// <summary>A barcode as a scanner sends it: only digits, 6 or more.</summary>
    private static bool LooksLikeBarcode(string q) => q.Length >= 6 && q.All(char.IsDigit);

    /// <summary>
    /// Search results, best first: exact barcode, then names starting with the text, then names /
    /// barcodes containing it (alphabetical inside each group). A barcode-like text only matches exactly.
    /// </summary>
    private List<ProductRow> Matches(string q)
    {
        if (q.Length == 0) return _products.ToList();
        if (LooksLikeBarcode(q))
        {
            var exact = _products.Where(p => p.Product.Barcode == q).ToList();
            if (exact.Count > 0) return exact;
        }
        return _products
            .Select(p => new
            {
                Row = p,
                Rank = p.Product.Barcode == q ? 0
                     : p.Product.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 1
                     : p.Product.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ? 2
                     : (p.Product.Barcode ?? "").Contains(q) ? 3 : -1
            })
            .Where(x => x.Rank >= 0)
            .OrderBy(x => x.Rank).ThenBy(x => x.Row.Product.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Row)
            .ToList();
    }

    /// <summary>Enter in the search box: add the exact barcode / top item, or say what was not found.</summary>
    private void OnEnter()
    {
        var q = _search.Trim();
        if (q.Length == 0) return;
        _notice.Children.Clear();

        var exact = _products.FirstOrDefault(p => !string.IsNullOrEmpty(p.Product.Barcode) && p.Product.Barcode == q);
        if (exact == null && LooksLikeBarcode(q))
        {
            // Never add a partly-matching product for a scanned code.
            ShowNotFound($"Barcode {q} not found.", q);
            return;
        }

        var item = exact ?? Matches(q).FirstOrDefault();
        if (item == null)
        {
            ShowNotFound($"No product found for \"{q}\".", null);
            return;
        }

        AddToCart(item.Product);
        if (_searchBox != null) _searchBox.Text = ""; // also refreshes the results
        FocusSearch(selectAll: false);
    }

    /// <summary>Phone camera: scan items one after another; each known barcode goes into the cart.</summary>
    private async Task ScanWithCamera()
    {
        _pendingNotFound = null;
        var unknown = await CameraScanner.ScanManyAsync(Navigation, code =>
        {
            var item = _products.FirstOrDefault(p => !string.IsNullOrEmpty(p.Product.Barcode) && p.Product.Barcode == code);
            if (item == null) return (ScanOutcome.NotFound, "");
            AddToCart(item.Product);
            var qty = _cart.FirstOrDefault(c => c.Product.Id == item.Product.Id)?.Qty ?? 1;
            var total = Math.Max(0, Subtotal - _discount);
            return (ScanOutcome.Added, $"{item.Product.Name} added · qty {qty:0.##}\nBill total {Rs(total)}");
        });
        if (unknown != null)
        {
            _pendingNotFound = unknown;
            Rebuild(); // shows the message (the page may not rebuild by itself after the camera closes)
        }
    }

    private void ShowNotFound(string message, string? barcode)
    {
        _notice.Add(new Label { Text = message, FontSize = 13, FontAttributes = FontAttributes.Bold, TextColor = Ui.Danger });
        if (barcode != null && Auth.IsAdmin)
        {
            _notice.Add(Ui.Secondary("Add new product with this barcode", async (_, _) =>
                await Go(ProductsPage.ProductForm(null, barcode, saved =>
                {
                    // Back on the Sale screen the new product is already in the cart.
                    AddToCart(saved);
                    _search = "";
                }))));
        }
        else if (barcode != null)
        {
            _notice.Add(Ui.Small("Ask the Admin to add this product."));
        }
        FocusSearch(selectAll: true); // the next scan replaces the wrong code
    }

    private void FocusSearch(bool selectAll)
    {
        var box = _searchBox;
        if (box == null) return;
        Dispatcher.Dispatch(() =>
        {
            box.Focus();
            if (selectAll && !string.IsNullOrEmpty(box.Text))
            {
                box.CursorPosition = 0;
                box.SelectionLength = box.Text.Length;
            }
        });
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
        var list = Matches(q).Take(q.Length == 0 ? (Ui.IsDesktop ? 10 : 5) : 15).ToList();
        if (q.Length == 0) _results.Add(new Label { Text = "Tap a product to add it", FontSize = 12, TextColor = Ui.Muted, Margin = new Thickness(6, 0, 0, 0) });
        if (list.Count == 0) return;
        // A scanned code with no exact match is never added by Enter, so nothing is marked then.
        bool enterAdds = q.Length > 0 && (!LooksLikeBarcode(q) || list.Any(x => x.Product.Barcode == q));
        var rows = new List<View>();
        for (int i = 0; i < list.Count; i++)
        {
            var p = list[i];
            var prod = p.Product;
            bool top = i == 0 && enterAdds; // what Enter will add
            var data = top && p.Stock > 0
                ? new RowData(prod.Name, $"{p.Stock:0.##} in stock", Rs(prod.SalePrice), "Enter ↵") { BadgeBg = Ui.Accent, BadgeInk = Ui.OnAccent }
                : new RowData(prod.Name, $"{p.Stock:0.##} in stock", Rs(prod.SalePrice), top ? "Enter ↵" : "+ Add", p.Stock <= 0);
            var row = Ui.Row(data, () => AddToCart(prod));
            if (top) row.Highlight(Ui.AccentSoft);
            rows.Add(row);
        }
        _results.Add(Ui.Group(rows));
    }

    private void AddToCart(Product p)
    {
        _pendingNotFound = null;
        var line = _cart.FirstOrDefault(c => c.Product.Id == p.Id);
        if (line == null) _cart.Add(new CartItem { Product = p, Qty = 1 });
        else line.Qty += 1;
        RefreshCart();
    }

    private decimal Subtotal => _cart.Sum(c => c.Product.SalePrice * c.Qty);

    private void RefreshCart()
    {
        _cartView.Children.Clear();
        var count = _cart.Sum(c => c.Qty);
        _cartTitle.Text = _cart.Count == 0 ? "Cart" : $"Cart · {count:0.##} item{(count == 1 ? "" : "s")}";
        if (_cart.Count == 0) _cartView.Add(new Label { Text = "Cart is empty", FontSize = 13, TextColor = Ui.Muted, Margin = new Thickness(4, 2, 0, 6) });

        foreach (var line in _cart.ToList())
        {
            var l = line;
            if (_cartView.Children.Count > 0) _cartView.Add(Ui.Separator());
            var minus = QtyButton("−");
            var plus = QtyButton("+");
            minus.Clicked += (_, _) => { l.Qty -= 1; if (l.Qty <= 0) _cart.Remove(l); RefreshCart(); };
            plus.Clicked += (_, _) => { l.Qty += 1; RefreshCart(); };

            var info = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
            info.Add(new Label { Text = l.Product.Name, FontSize = 14, FontFamily = Ui.FontStrong, TextColor = Ui.Ink, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation });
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
                    new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(new GridLength(80))
                },
                ColumnSpacing = 6,
                Padding = new Thickness(4, 7)
            };
            grid.Add(info, 0, 0);
            grid.Add(minus, 1, 0);
            grid.Add(new Label { Text = l.Qty.ToString("0.##"), FontFamily = Ui.FontStrong, FontSize = 14, TextColor = Ui.Ink, VerticalOptions = LayoutOptions.Center, HorizontalTextAlignment = TextAlignment.Center, MinimumWidthRequest = 22 }, 2, 0);
            grid.Add(plus, 3, 0);
            grid.Add(new Label { Text = Rs(l.Product.SalePrice * l.Qty), FontFamily = Ui.FontStrong, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.End, VerticalOptions = LayoutOptions.Center }, 4, 0);
            _cartView.Add(grid);
        }

        _totals.Children.Clear();
        var total = Math.Max(0, Subtotal - _discount);
        _totals.Add(new Label { Text = $"Subtotal {Rs(Subtotal)} · Discount {Rs(_discount)}", FontSize = 12, TextColor = Ui.Muted, Margin = new Thickness(4, 4, 0, 0) });
        var totalRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Margin = new Thickness(4, 0, 0, 4) };
        totalRow.Add(new Label { Text = "Total", FontSize = 15, TextColor = Ui.Muted, VerticalOptions = LayoutOptions.Center }, 0, 0);
        totalRow.Add(new Label { Text = Rs(total), FontSize = 26, FontFamily = Ui.FontStrong, TextColor = Ui.Ink }, 1, 0);
        _totals.Add(totalRow);
        if (_payButton != null) _payButton.Text = $"Pay {Rs(total)}";
    }

    private static Button QtyButton(string text) => new()
    {
        Text = text, WidthRequest = 30, HeightRequest = 30, Padding = 0, FontSize = 16, FontFamily = Ui.FontStrong,
        BackgroundColor = Colors.White, TextColor = Ui.Ink, BorderColor = Ui.WellStroke, BorderWidth = 1, CornerRadius = 15
    };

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
        ClearPage();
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
        _payKind = PaymentKinds.Cash; // next bill starts as cash again
        RefreshAlerts();
        if (AppSettings.PrintAfterSale && Export.ReceiptPrinter.IsSet)
        {
            var saved = GetSale(sale.Id);
            if (saved != null) await InvoicePage.PrintReceipt(this, saved);
        }
        await Go(new InvoicePage(sale.Id));
    }
}
