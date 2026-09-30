using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Dashboard: 8 statistic tiles, Sales Overview line chart, Customer Mix donut,
    /// Upcoming Occasions, Top Customers and Recent Transactions.
    /// MainForm opens it with:  new DashboardForm(_api, _session)
    /// </summary>
    public class DashboardForm : Form
    {
        private const int Gap = 16;
        private const int TileHeight = 92;
        private const int RowHeight = 56;

        private readonly DashboardService _service;
        private readonly CustomerService _customerService;
        private readonly SessionContext _session;

        private readonly Panel pnlScroll = new();
        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly Label lblStatus = new();
        private readonly RoundedButton btnRetry = new();

        private readonly StatCard[] _tiles = new StatCard[8];

        private readonly CardPanel cardSales = new();
        private readonly LineChart chartSales = new();
        private readonly CardPanel cardMix = new();
        private readonly DonutChart chartMix = new();
        private readonly CardPanel cardOccasions = new();
        private readonly CardPanel cardTop = new();
        private readonly CardPanel cardRecent = new();

        private readonly Label lblOccasionsEmpty = new();
        private readonly Label lblTopEmpty = new();
        private readonly Label lblRecentEmpty = new();

        private readonly List<ListRow> _occasionRows = new();
        private readonly List<ListRow> _topRows = new();
        private readonly List<ListRow> _recentRows = new();

        /// <summary>Raised when the person clicks a tile that should switch to another module (by sidebar label).</summary>
        public event Action<string>? NavigateToModule;

        public DashboardForm(ApiClient api, SessionContext session)
        {
            _service = new DashboardService(api);
            _customerService = new CustomerService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Dashboard";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            ClientSize = new Size(1080, 700);
            StartPosition = FormStartPosition.CenterScreen;

            pnlScroll.Dock = DockStyle.Fill;
            pnlScroll.AutoScroll = true;
            pnlScroll.AutoScrollMargin = new Size(0, 24);
            pnlScroll.BackColor = FloraTheme.SoftBackground;
            pnlScroll.Resize += (_, _) => LayoutCards();
            Controls.Add(pnlScroll);

            // ---- title ----

            string firstName = (_session.FullName ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? string.Empty;

            lblTitle.Text = "Dashboard";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;

            lblSubtitle.Text = firstName.Length > 0
                ? $"Welcome back, {firstName}. Here is how the shop is doing."
                : "Here is how the shop is doing.";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;

            lblStatus.AutoSize = false;
            lblStatus.Size = new Size(700, 40);
            lblStatus.ForeColor = FloraTheme.Danger;
            lblStatus.Visible = false;

            btnRetry.Text = "Try again";
            btnRetry.Size = new Size(100, 34);
            FloraTheme.StyleSecondary(btnRetry);
            btnRetry.Visible = false;
            btnRetry.Click += async (_, _) => await LoadAsync();

            pnlScroll.Controls.Add(lblTitle);
            pnlScroll.Controls.Add(lblSubtitle);
            pnlScroll.Controls.Add(lblStatus);
            pnlScroll.Controls.Add(btnRetry);

            // ---- statistic tiles ----

            var violet = (Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217));
            var green = (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 140, 70));
            var pink = (Color.FromArgb(252, 231, 243), Color.FromArgb(190, 24, 93));
            var blue = (Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235));
            var amber = (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9));
            var rose = (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28));
            var teal = (Color.FromArgb(204, 251, 241), Color.FromArgb(13, 148, 136));

            var defs = new (IconKind Icon, (Color Back, Color Fore) Colors, string Caption)[]
            {
                (IconKind.Users, violet, "Total Customers"),
                (IconKind.CheckCircle, green, "Active Customers"),
                (IconKind.Receipt, pink, "Today's Sales"),
                (IconKind.Trend, blue, "Monthly Sales"),
                (IconKind.Card, amber, "Outstanding Balances"),
                (IconKind.Star, violet, "Points Balance"),
                (IconKind.Calendar, rose, "Upcoming Occasions"),
                (IconKind.UserPlus, teal, "New Customers")
            };

            for (int i = 0; i < defs.Length; i++)
            {
                var tile = new StatCard
                {
                    Icon = defs[i].Icon,
                    IconBack = defs[i].Colors.Back,
                    IconFore = defs[i].Colors.Fore
                };

                tile.SetValues(FloraTheme.Dash, defs[i].Caption);

                _tiles[i] = tile;
                pnlScroll.Controls.Add(tile);
            }

            // Clickable tiles: jump straight to the module they summarize.
            MakeTileClickable(_tiles[0], "Customers");
            MakeTileClickable(_tiles[1], "Customers");
            MakeTileClickable(_tiles[2], "Sales Transactions");
            MakeTileClickable(_tiles[3], "Sales Transactions");
            MakeTileClickable(_tiles[4], "Credit & Balances");
            MakeTileClickable(_tiles[5], "Loyalty & Rewards");
            MakeTileClickable(_tiles[6], "Occasions & Reminders");
            MakeTileClickable(_tiles[7], "Customers");

            // ---- chart cards ----

            AddHeader(cardSales, "Sales Overview", "Last 6 months");
            cardSales.Controls.Add(chartSales);

            AddHeader(cardMix, "Customer Mix", "New vs returning customers");
            cardMix.Controls.Add(chartMix);

            // ---- list cards ----

            // 90 days (DashboardController.UpcomingOccasionDays); reminders use a 14-day window.
            AddHeader(cardOccasions, "Occasions in the next 90 days", "Birthdays, anniversaries and other occasions");
            AddHeader(cardTop, "Top Customers", "By total spent");
            AddHeader(cardRecent, "Recent Transactions", "Latest sales");

            SetupEmpty(lblOccasionsEmpty, cardOccasions, "No occasions in the next 90 days.");
            SetupEmpty(lblTopEmpty, cardTop, "No sales recorded yet.");
            SetupEmpty(lblRecentEmpty, cardRecent, "No sales recorded yet.");

            foreach (var card in new[] { cardSales, cardMix, cardOccasions, cardTop, cardRecent })
                pnlScroll.Controls.Add(card);

            ResumeLayout(false);
            PerformLayout();

            LayoutCards();
        }

        /// <summary>
        /// Clicking the tile opens the module it summarizes (MainForm does nothing if the role has no such item).
        /// A module the shop's plan does not include is not in the sidebar, so its tile is not a link either.
        /// </summary>
        private void MakeTileClickable(StatCard tile, string moduleLabel)
        {
            if (_session.IsModuleLocked(moduleLabel))
                return;

            PageKit.MakeClickable(tile, $"Open {moduleLabel}", () => NavigateToModule?.Invoke(moduleLabel));
        }

        private static void AddHeader(CardPanel card, string title, string subtitle)
        {
            card.Controls.Add(new Label
            {
                Text = title,
                Font = FloraTheme.Heading(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 14)
            });

            card.Controls.Add(new Label
            {
                Text = subtitle,
                Font = FloraTheme.Regular(8.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(21, 40)
            });
        }

        private static void SetupEmpty(Label label, CardPanel card, string text)
        {
            label.Text = text;
            label.ForeColor = FloraTheme.TextMuted;
            label.AutoSize = true;
            label.Location = new Point(20, 76);
            label.Visible = false;
            card.Controls.Add(label);
        }

        // =========================================================
        // LAYOUT (recalculated when the window is resized)
        // =========================================================

        private void LayoutCards()
        {
            // The Resize event can fire before every tile has been created.
            if (_tiles[_tiles.Length - 1] == null)
                return;

            int w = Math.Max(760, PageKit.UsableWidth(pnlScroll) - 4);

            lblTitle.Location = new Point(0, 0);
            lblSubtitle.Location = new Point(2, 42);

            int y = 74;

            if (lblStatus.Visible)
            {
                lblStatus.Location = new Point(0, y);
                btnRetry.Location = new Point(0, y + 42);
                y += 92;
            }

            // tiles: 2 rows x 4
            int tileW = (w - 3 * Gap) / 4;

            for (int i = 0; i < _tiles.Length; i++)
            {
                int row = i / 4;
                int col = i % 4;

                _tiles[i].SetBounds(
                    col * (tileW + Gap),
                    y + row * (TileHeight + Gap),
                    tileW,
                    TileHeight);
            }

            y += 2 * TileHeight + 2 * Gap;

            // charts
            const int chartHeight = 310;
            int salesW = (int)((w - Gap) * 0.64);
            int mixW = w - Gap - salesW;

            cardSales.SetBounds(0, y, salesW, chartHeight);
            cardMix.SetBounds(salesW + Gap, y, mixW, chartHeight);

            chartSales.SetBounds(16, 70, salesW - 32, chartHeight - 70 - 14);
            chartMix.SetBounds(16, 66, mixW - 32, chartHeight - 66 - 12);

            y += chartHeight + Gap;

            // lists
            const int listHeight = 350;
            int halfW = (w - Gap) / 2;

            cardOccasions.SetBounds(0, y, halfW, listHeight);
            cardTop.SetBounds(halfW + Gap, y, w - halfW - Gap, listHeight);

            PlaceRows(cardOccasions, _occasionRows);
            PlaceRows(cardTop, _topRows);

            y += listHeight + Gap;

            const int recentHeight = 66 + 6 * RowHeight + 16;

            cardRecent.SetBounds(0, y, w, recentHeight);
            PlaceRows(cardRecent, _recentRows);
        }

        private static void PlaceRows(CardPanel card, List<ListRow> rows)
        {
            for (int i = 0; i < rows.Count; i++)
                rows[i].SetBounds(20, 68 + i * RowHeight, card.Width - 40, RowHeight);
        }

        // =========================================================
        // LOAD DATA
        // =========================================================

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetSummaryAsync(_session.ViewBranchId);

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    lblStatus.Text = "Could not load the dashboard: " + result.Message;
                    lblStatus.Visible = true;
                    btnRetry.Visible = true;
                    LayoutCards();
                    return;
                }

                lblStatus.Visible = false;
                btnRetry.Visible = false;

                Apply(result.Data);
                LayoutCards();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void Apply(DashboardSummaryDto d)
        {
            _tiles[0].SetValues(d.TotalCustomers.ToString("N0"), "Total Customers", $"+{d.NewCustomersThisMonth} this month");
            _tiles[1].SetValues(d.ActiveCustomers.ToString("N0"), "Active Customers");
            _tiles[2].SetValues(FloraTheme.Money(d.TodaysSales), "Today's Sales");
            _tiles[3].SetValues(FloraTheme.Money(d.MonthlySales), "Monthly Sales", d.MonthLabel);
            _tiles[4].SetValues(FloraTheme.Money(d.OutstandingBalances), "Outstanding Balances");
            _tiles[5].SetValues(d.PointsBalance.ToString("N0"), "Points Balance");
            _tiles[6].SetValues(d.UpcomingOccasionsCount.ToString("N0"), "Upcoming Occasions", "Next 90 days");
            _tiles[7].SetValues(d.NewCustomersThisMonth.ToString("N0"), "New Customers", "This month");

            chartSales.SetData(d.SalesByMonth.Select(m => (m.Label, m.Total)));

            chartMix.SetData(
                "New", d.NewCustomerMix, FloraTheme.Primary,
                "Returning", d.ReturningCustomerMix, Color.FromArgb(221, 214, 254));

            FillOccasions(d.UpcomingOccasions);
            FillTopCustomers(d.TopCustomers);
            FillRecent(d.RecentTransactions);
        }

        private void FillOccasions(List<UpcomingOccasionItemDto> items)
        {
            ClearRows(cardOccasions, _occasionRows);

            foreach (var o in items)
            {
                Color fill, fore;

                if (o.DaysAway <= 7)
                {
                    fill = Color.FromArgb(254, 226, 226);
                    fore = Color.FromArgb(185, 28, 28);
                }
                else if (o.DaysAway <= 30)
                {
                    fill = Color.FromArgb(254, 243, 199);
                    fore = Color.FromArgb(180, 83, 9);
                }
                else
                {
                    fill = Color.FromArgb(237, 233, 254);
                    fore = Color.FromArgb(109, 40, 217);
                }

                string person =
                    !string.IsNullOrWhiteSpace(o.PersonAssociated) &&
                    !string.Equals(o.PersonAssociated!.Trim(), o.CustomerName, StringComparison.OrdinalIgnoreCase)
                        ? $" ({o.PersonAssociated!.Trim()})"
                        : string.Empty;

                var row = new ListRow
                {
                    LeadText = o.DaysAway == 0 ? "Today" : $"{o.DaysAway}d",
                    LeadFill = fill,
                    LeadFore = fore,
                    Title = o.CustomerName,
                    Subtitle = $"{o.OccasionType}{person} {FloraTheme.Bullet} {o.NextDate:MMM d}"
                };

                int customerId = o.CustomerId;
                row.Cursor = Cursors.Hand;
                row.Click += async (_, _) => await OpenCustomerAsync(customerId);

                AddRow(cardOccasions, _occasionRows, row);
            }

            lblOccasionsEmpty.Visible = _occasionRows.Count == 0;
        }

        private void FillTopCustomers(List<TopCustomerDto> items)
        {
            ClearRows(cardTop, _topRows);

            decimal max = items.Count > 0 ? items.Max(i => i.TotalSpent) : 0m;

            for (int i = 0; i < items.Count; i++)
            {
                var c = items[i];

                Color fill, fore;

                switch (i)
                {
                    case 0:
                        fill = Color.FromArgb(254, 243, 199);
                        fore = Color.FromArgb(180, 83, 9);
                        break;
                    case 1:
                        fill = Color.FromArgb(240, 240, 244);
                        fore = Color.FromArgb(90, 90, 105);
                        break;
                    case 2:
                        fill = Color.FromArgb(255, 228, 205);
                        fore = Color.FromArgb(194, 65, 12);
                        break;
                    default:
                        fill = Color.FromArgb(237, 233, 254);
                        fore = Color.FromArgb(109, 40, 217);
                        break;
                }

                var row = new ListRow
                {
                    LeadText = (i + 1).ToString(),
                    LeadFill = fill,
                    LeadFore = fore,
                    LeadRound = true,
                    Title = c.CustomerName,
                    RightText = FloraTheme.Money(c.TotalSpent),
                    Progress = max > 0 ? (float)(c.TotalSpent / max) : 0f
                };

                int customerId = c.CustomerId;
                row.Cursor = Cursors.Hand;
                row.Click += async (_, _) => await OpenCustomerAsync(customerId);

                AddRow(cardTop, _topRows, row);
            }

            lblTopEmpty.Visible = _topRows.Count == 0;
        }

        private void FillRecent(List<RecentTransactionDto> items)
        {
            ClearRows(cardRecent, _recentRows);

            foreach (var t in items)
            {
                (Color fill, Color fore) = StatusColors(t.PaymentStatus);

                AddRow(cardRecent, _recentRows, new ListRow
                {
                    LeadText = InitialsOf(t.CustomerName),
                    LeadFill = FloraTheme.SoftPurple,
                    LeadFore = FloraTheme.Primary,
                    LeadRound = true,
                    Title = t.CustomerName,
                    Subtitle = $"{t.Reference} {FloraTheme.Bullet} {t.TransactionDate:yyyy-MM-dd}",
                    RightText = FloraTheme.Money(t.TotalAmount),
                    PillText = t.PaymentStatus.ToLowerInvariant(),
                    PillFill = fill,
                    PillFore = fore
                });
            }

            lblRecentEmpty.Visible = _recentRows.Count == 0;
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private async Task OpenCustomerAsync(int customerId)
        {
            using var dialog = new CustomerProfileForm(_customerService, _session, customerId);
            dialog.ShowDialog(this);
        }

        private static void ClearRows(CardPanel card, List<ListRow> rows)
        {
            foreach (var row in rows)
            {
                card.Controls.Remove(row);
                row.Dispose();
            }

            rows.Clear();
        }

        private static void AddRow(CardPanel card, List<ListRow> rows, ListRow row)
        {
            rows.Add(row);
            card.Controls.Add(row);
        }

        private static (Color Fill, Color Fore) StatusColors(string status)
        {
            string s = (status ?? string.Empty).ToLowerInvariant();

            if (s.Contains("partial"))
                return (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9));

            if (s.Contains("credit"))
                return (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28));

            if (s.Contains("paid"))
                return (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 120, 60));

            return (FloraTheme.NeutralSoft, FloraTheme.NeutralText);
        }

        private static string InitialsOf(string name)
        {
            var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                return "?";

            string first = parts[0].Substring(0, 1);
            string last = parts.Length > 1 ? parts[^1].Substring(0, 1) : string.Empty;

            return (first + last).ToUpperInvariant();
        }
    }
}
