using Shop.App.Data;
using Shop.App.Export;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

public class ReportsPage : BasePage
{
    private string _period = "Today";

    public ReportsPage() : base("Reports") { }

    protected override void Build()
    {
        Add(Ui.H1("Reports"));
        Add(InvoicesPage.Chips(Periods, _period, p => { _period = p; Stack.Children.Clear(); Build(); }));

        var from = PeriodStart(_period);
        var sales = Sales(from);
        var expenses = Expenses(from).Sum(e => e.Amount);
        var profit = sales.Sum(s => s.Profit);
        Add(Ui.Tiles(
            Ui.Stat("Sales", Rs(sales.Sum(s => s.Total))),
            Ui.Stat("Gross profit", Rs(profit)),
            Ui.Stat("Bills", sales.Count.ToString()),
            Ui.Stat("Expenses", Rs(expenses))));
        Add(Ui.Card(new Label { Text = $"Net profit: {Rs(profit - expenses)}", FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Brand, 14));

        int days = _period == "Month" ? 14 : 7;
        Add(Ui.H2($"Daily sales (last {days} days)"));
        var recent = Sales(DateTime.Today.AddDays(-days + 1));
        var daily = Enumerable.Range(0, days).Select(i => DateTime.Today.AddDays(i - days + 1))
            .Select(d => (Day: d, Total: recent.Where(s => s.SaleDate.Date == d).Sum(s => s.Total))).ToList();
        var max = Math.Max(1, daily.Max(d => d.Total));
        var chart = new Grid { HeightRequest = 170, ColumnSpacing = days > 7 ? 4 : 10 };
        for (int i = 0; i < daily.Count; i++)
        {
            chart.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var col = new VerticalStackLayout { VerticalOptions = LayoutOptions.End, Spacing = 4 };
            col.Add(new Label { Text = daily[i].Total >= 1000 ? (daily[i].Total / 1000).ToString("0.#") + "k" : daily[i].Total.ToString("0"), FontSize = 9, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
            col.Add(new BoxView { HeightRequest = Math.Max(2, (double)(daily[i].Total / max) * 120), Color = i == daily.Count - 1 ? Ui.Brand : Color.FromArgb("#9CC9B6"), CornerRadius = new CornerRadius(3, 3, 0, 0) });
            col.Add(new Label { Text = days > 7 ? daily[i].Day.ToString("dd") : daily[i].Day.ToString("ddd"), FontSize = 10, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
            chart.Add(col, i, 0);
        }
        Add(Ui.Card(chart));

        Add(Ui.H2("Open a report"));
        foreach (var r in Reports.Names)
        {
            var name = r;
            Add(Ui.Row(new RowData(name, Reports.Describe(name), "›"), () => Go(new ReportViewPage(name, _period))));
        }
    }
}

/// <summary>Shows the report's data on screen first; export buttons are at the bottom.</summary>
public class ReportViewPage : BasePage
{
    private readonly string _name;
    private string _period;

    public ReportViewPage(string name, string period) : base(name)
    {
        _name = name;
        _period = period;
    }

    protected override void Build()
    {
        var r = Reports.Build(_name, _period);
        Add(Ui.H1(r.Title));
        if (Reports.UsesPeriod(_name))
            Add(InvoicesPage.Chips(Periods, _period, p => { _period = p; Stack.Children.Clear(); Build(); }));
        Add(Ui.Small(r.Subtitle));

        if (r.Summary.Count > 0) Add(Ui.Tiles(r.Summary.Select(x => Ui.Stat(x.Label, x.Value)).ToArray()));

        var table = new VerticalStackLayout { Spacing = 8 };
        table.Add(InvoicePage.TableRow(r.Columns[0], r.Columns[1], r.Columns[2], r.Columns[3], header: true));
        foreach (var row in r.Rows.Take(300))
            table.Add(InvoicePage.TableRow(row[0], row[1], row[2], row[3]));
        if (r.Rows.Count == 0) table.Add(Ui.Small("No data for this period."));
        if (r.Rows.Count > 300) table.Add(Ui.Small($"Showing 300 of {r.Rows.Count} rows. Export to see all."));
        Add(Ui.Card(table));

        var stamp = DateTime.Now.ToString("yyyy-MM-dd HHmm");
        Add(Ui.TwoCol(
            Ui.Secondary("Export Excel", async (_, _) =>
            {
                try { await Documents.DeliverAsync($"{r.Title} {stamp}.xlsx", Documents.ReportXlsx(r), r.Title); }
                catch (Exception ex) { await Info("Export failed: " + ex.Message); }
            }),
            Ui.Primary("Export PDF", async (_, _) =>
            {
                try { await Documents.DeliverAsync($"{r.Title} {stamp}.pdf", Documents.ReportPdf(r), r.Title); }
                catch (Exception ex) { await Info("Export failed: " + ex.Message); }
            })));
    }
}
