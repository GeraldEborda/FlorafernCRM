using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Business Intelligence (Owner / Manager): analytics from the sales data and
    /// recommended customer-retention actions. Every action shows the data it is based on.
    /// Create it with:  new BusinessIntelligenceForm(apiClient, sessionContext)
    /// </summary>
    public class BusinessIntelligenceForm : Form
    {
        private const int Gap = 16;
        private const int TileHeight = 92;
        private const int RowHeight = 56;

        private readonly BusinessIntelligenceService _service;
        private readonly SessionContext _session;

        private readonly Panel pnlScroll = new();
        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly Label lblStatus = new();
        private readonly RoundedButton btnRetry = new();

        private readonly StatCard[] _tiles = new StatCard[8];

        private readonly CardPanel cardRevenue = new();
        private readonly LineChart chartRevenue = new();
        private readonly CardPanel cardSegments = new();
        private readonly CardPanel cardProducts = new();
        private readonly CardPanel cardPayments = new();

        private readonly Label lblActionsTitle = new();
        private readonly Label lblActionsSubtitle = new();

        private readonly List<ListRow> _segmentRows = new();
        private readonly List<ListRow> _productRows = new();
        private readonly List<ListRow> _paymentRows = new();
        private readonly List<CardPanel> _actionCards = new();

        private int _lastWidth;

        private readonly ApiClient _api;

        /// <summary>Asks MainForm to open another module (e.g. "Customers") when a tile, card or row is clicked.</summary>
        public event Action<string>? NavigateToModule;

        public BusinessIntelligenceForm(ApiClient api, SessionContext session)
        {
            _api = api;
            _service = new BusinessIntelligenceService(api);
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

            Text = "Business Intelligence";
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

            lblTitle.Text = "Business Intelligence";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;

            lblSubtitle.Text = "Customer analytics and recommended retention actions";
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

            // ---- KPI tiles ----

            var violet = (Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217));
            var green = (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 140, 70));
            var pink = (Color.FromArgb(252, 231, 243), Color.FromArgb(190, 24, 93));
            var blue = (Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235));
            var amber = (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9));
            var rose = (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28));
            var teal = (Color.FromArgb(204, 251, 241), Color.FromArgb(13, 148, 136));

            var defs = new (IconKind Icon, (Color Back, Color Fore) Colors, string Caption)[]
            {
                (IconKind.Trend, blue, "Revenue (12 months)"),
                (IconKind.Receipt, pink, "Transactions (12 months)"),
                (IconKind.Card, amber, "Average Order Value"),
                (IconKind.CheckCircle, green, "Active Customers (90 days)"),
                (IconKind.Users, violet, "Repeat Customer Rate"),
                (IconKind.Calendar, teal, "90-Day Retention"),
                (IconKind.Bell, rose, "At-Risk Customers"),
                (IconKind.Chart, blue, "Revenue vs Previous 30 Days")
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

            // Tiles open the screen behind the number. "At-Risk Customers" jumps to its retention action below.
            LinkToModule(_tiles[0], "Sales Transactions");
            LinkToModule(_tiles[1], "Sales Transactions");
            LinkToModule(_tiles[2], "Sales Transactions");
            LinkToModule(_tiles[3], "Customers");
            LinkToModule(_tiles[4], "Customers");
            LinkToModule(_tiles[5], "Customers");
            PageKit.MakeClickable(_tiles[6], "Show the win-back action", () => JumpToAction("win-back"));
            LinkToModule(_tiles[7], "Reports");

            // ---- chart + list cards ----

            AddHeader(cardRevenue, "Monthly Revenue", "Sales per month, last 12 months");
            cardRevenue.Controls.Add(chartRevenue);

            AddHeader(cardSegments, "Customer Segments", "Grouped by how recently and how often they buy");
            // Item lines before points or manual discounts (other revenue figures are after discounts).
            AddHeader(cardProducts, "Top Products", "Gross sales (before discounts)");
            AddHeader(cardPayments, "Payment Methods", "Share of transactions");

            foreach (var card in new[] { cardRevenue, cardSegments, cardProducts, cardPayments })
                pnlScroll.Controls.Add(card);

            // Cards open the matching screen; segment rows start a campaign (see FillSegments).
            LinkToModule(cardRevenue, "Reports");
            LinkToModule(cardProducts, "Products");
            LinkToModule(cardPayments, "Sales Transactions");

            lblActionsTitle.Text = "Recommended Retention Actions";
            lblActionsTitle.Font = FloraTheme.Heading(15F);
            lblActionsTitle.ForeColor = FloraTheme.PrimaryDark;
            lblActionsTitle.AutoSize = true;
            lblActionsTitle.UseMnemonic = false;

            lblActionsSubtitle.Text = "Each action shows the numbers it is based on, so you can see why it is recommended.";
            lblActionsSubtitle.ForeColor = FloraTheme.TextMuted;
            lblActionsSubtitle.AutoSize = true;
            lblActionsSubtitle.UseMnemonic = false;

            pnlScroll.Controls.Add(lblActionsTitle);
            pnlScroll.Controls.Add(lblActionsSubtitle);

            ResumeLayout(false);
            PerformLayout();

            LayoutCards();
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

        // =========================================================
        // LAYOUT
        // =========================================================

        private void LayoutCards()
        {
            if (_tiles[_tiles.Length - 1] == null)
                return;

            int w = Math.Max(760, PageKit.UsableWidth(pnlScroll) - 4);
            _lastWidth = w;

            lblTitle.Location = new Point(0, 0);
            lblSubtitle.Location = new Point(2, 42);

            int y = 74;

            if (lblStatus.Visible)
            {
                lblStatus.Location = new Point(0, y);
                btnRetry.Location = new Point(0, y + 42);
                y += 92;
            }

            int tileW = (w - 3 * Gap) / 4;

            for (int i = 0; i < _tiles.Length; i++)
            {
                _tiles[i].SetBounds(
                    (i % 4) * (tileW + Gap),
                    y + (i / 4) * (TileHeight + Gap),
                    tileW,
                    TileHeight);
            }

            y += 2 * TileHeight + 2 * Gap;

            // revenue chart + segments
            const int rowCardHeight = 424;
            int leftW = (int)((w - Gap) * 0.60);
            int rightW = w - Gap - leftW;

            cardRevenue.SetBounds(0, y, leftW, rowCardHeight);
            cardSegments.SetBounds(leftW + Gap, y, rightW, rowCardHeight);
            chartRevenue.SetBounds(16, 70, leftW - 32, rowCardHeight - 70 - 14);
            PlaceRows(cardSegments, _segmentRows);

            y += rowCardHeight + Gap;

            // products + payments
            const int listHeight = 66 + 6 * RowHeight + 16;
            int half = (w - Gap) / 2;

            cardProducts.SetBounds(0, y, half, listHeight);
            cardPayments.SetBounds(half + Gap, y, w - half - Gap, listHeight);
            PlaceRows(cardProducts, _productRows);
            PlaceRows(cardPayments, _paymentRows);

            y += listHeight + Gap + 8;

            // actions
            lblActionsTitle.Location = new Point(0, y);
            lblActionsSubtitle.Location = new Point(2, y + 34);
            y += 68;

            foreach (var card in _actionCards)
            {
                card.SetBounds(0, y, w, card.Height);
                y += card.Height + Gap;
            }
        }

        private static void PlaceRows(CardPanel card, List<ListRow> rows)
        {
            for (int i = 0; i < rows.Count; i++)
                rows[i].SetBounds(20, 68 + i * RowHeight, card.Width - 40, RowHeight);
        }

        // =========================================================
        // LOAD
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
                    lblStatus.Text = "Could not load the analytics: " + result.Message;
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

        private void Apply(BiSummaryDto d)
        {
            lblSubtitle.Text =
                $"{d.PeriodLabel}   {FloraTheme.Bullet}   {d.TotalTransactions:N0} transactions analysed   {FloraTheme.Bullet}   " +
                $"{d.BuyingCustomers:N0} buying customers";

            string change = d.RevenueChangePercent.ToString("+0.#;-0.#;0") + "%";

            _tiles[0].SetValues(FloraTheme.Money(d.TotalRevenue), "Revenue (12 months)", d.PeriodLabel);
            _tiles[1].SetValues(d.Orders.ToString("N0"), "Transactions (12 months)", $"{d.TotalTransactions:N0} all-time");
            _tiles[2].SetValues(FloraTheme.Money(d.AverageOrderValue), "Average Order Value", "per transaction");
            _tiles[3].SetValues(d.ActiveCustomers90Days.ToString("N0"), "Active Customers (90 days)", $"of {d.BuyingCustomers:N0} who bought");
            _tiles[4].SetValues($"{d.RepeatRatePercent:0}%", "Repeat Customer Rate", "bought 2 or more times");
            _tiles[5].SetValues($"{d.Retention90DayPercent:0}%", "90-Day Retention", "came back after 91-180 days");
            _tiles[6].SetValues(d.AtRiskCustomers.ToString("N0"), "At-Risk Customers", "need a win-back");
            _tiles[7].SetValues(change, "Revenue vs Previous 30 Days",
                d.RevenueChangePercent >= 0 ? "sales are growing" : "sales are falling");

            _tiles[6].NoteColor = FloraTheme.Warning;
            _tiles[7].NoteColor = d.RevenueChangePercent >= 0 ? FloraTheme.Success : FloraTheme.Danger;

            chartRevenue.SetData(d.Monthly.Select(m => (m.Label, m.Revenue)));

            FillSegments(d.Segments);
            FillProducts(d.TopProducts);
            FillPayments(d.PaymentMix);
            FillActions(d.Actions);
        }

        private void FillSegments(List<BiSegmentDto> segments)
        {
            ClearRows(cardSegments, _segmentRows);

            foreach (var s in segments)
            {
                (Color fill, Color fore) = SegmentColors(s.Name);

                var row = new ListRow
                {
                    LeadText = s.Customers.ToString(),
                    LeadFill = fill,
                    LeadFore = fore,
                    Title = s.Name,
                    Subtitle = s.Description,
                    RightText = $"{s.RevenueSharePercent:0}% of revenue",
                    Progress = (float)(s.RevenueSharePercent / 100.0)
                };

                string segment = s.Name;
                PageKit.MakeClickable(row, $"Start a marketing campaign for {segment}", async () => await StartCampaignAsync(segment));

                AddRow(cardSegments, _segmentRows, row);
            }
        }

        private void FillProducts(List<BiProductDto> products)
        {
            ClearRows(cardProducts, _productRows);

            decimal max = products.Count > 0 ? products.Max(p => p.Revenue) : 0m;
            int rank = 1;

            foreach (var p in products.Take(6))
            {
                var row = new ListRow
                {
                    LeadText = rank.ToString(),
                    LeadRound = true,
                    Title = p.Name,
                    Subtitle = $"{p.Quantity:N0} sold",
                    RightText = FloraTheme.Money(p.Revenue),
                    Progress = max > 0 ? (float)(p.Revenue / max) : 0f
                };

                AddRow(cardProducts, _productRows, row);

                rank++;
            }
        }

        private void FillPayments(List<BiPaymentDto> payments)
        {
            ClearRows(cardPayments, _paymentRows);

            foreach (var p in payments.Take(6))
            {
                var row = new ListRow
                {
                    LeadText = p.Count.ToString(),
                    Title = p.Method,
                    Subtitle = $"{p.Count:N0} transactions {FloraTheme.Bullet} {FloraTheme.Money(p.Amount)}",
                    RightText = $"{p.SharePercent:0}%",
                    Progress = (float)(p.SharePercent / 100.0)
                };

                AddRow(cardPayments, _paymentRows, row);
            }
        }

        private static (Color Fill, Color Fore) SegmentColors(string name) => name switch
        {
            "Champions" => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 120, 60)),
            "Loyal" => (Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217)),
            "New & Promising" => (Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235)),
            "At Risk" => (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9)),
            "Needs Attention" => (Color.FromArgb(255, 228, 205), Color.FromArgb(194, 65, 12)),
            _ => (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28))
        };

        // =========================================================
        // RETENTION ACTION CARDS
        // =========================================================

        private void LinkToModule(Control target, string moduleLabel) =>
            PageKit.MakeClickable(target, $"Open {moduleLabel}", () => NavigateToModule?.Invoke(moduleLabel));

        /// <summary>
        /// Opens a new campaign with this segment as its audience; after saving, shows Marketing Campaigns.
        /// Campaigns need the Actions feature, which every plan with Business Intelligence includes.
        /// </summary>
        private async Task StartCampaignAsync(string segment)
        {
            if (!PlanGate.Allow(this, _session, Feature.Actions, "Marketing campaigns"))
                return;

            var campaigns = new CampaignService(_api);
            var audiences = await campaigns.GetAudiencesAsync();

            if (this.IsGone())
                return;

            if (!audiences.Success || audiences.Data == null)
            {
                MessageBox.Show(this, audiences.Message, "Unable to start a campaign", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using var dialog = new CampaignEditForm(campaigns, audiences.Data, presetAudience: segment);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                NavigateToModule?.Invoke("Marketing Campaigns");
        }

        private void JumpToAction(string key)
        {
            var card = _actionCards.FirstOrDefault(c => (c.Tag as string) == key);

            if (card == null)
            {
                MessageBox.Show(
                    this,
                    "There is no recommended action of this type right now - nice work!",
                    "Business Intelligence",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            pnlScroll.ScrollControlIntoView(card);
            FlashCard(card);
        }

        private void FlashCard(CardPanel card)
        {
            Color original = card.BorderColor;
            card.BorderColor = FloraTheme.Primary;
            card.Invalidate();

            var timer = new System.Windows.Forms.Timer { Interval = 900 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                card.BorderColor = original;
                card.Invalidate();
            };
            timer.Start();
        }

        private void FillActions(List<RetentionActionDto> actions)
        {
            foreach (var card in _actionCards)
            {
                pnlScroll.Controls.Remove(card);
                card.Dispose();
            }

            _actionCards.Clear();

            int width = Math.Max(760, _lastWidth > 0 ? _lastWidth : PageKit.UsableWidth(pnlScroll) - 4);

            foreach (var action in actions)
            {
                var card = BuildActionCard(action, width);
                _actionCards.Add(card);
                pnlScroll.Controls.Add(card);
            }
        }

        private CardPanel BuildActionCard(RetentionActionDto a, int width)
        {
            const int rightColumn = 250;

            var card = new CardPanel
            {
                Size = new Size(width, 214),
                Radius = 10,
                Tag = a.Key
            };

            // title + priority
            var titleFont = FloraTheme.Heading(12F);

            var lblName = new Label
            {
                Text = a.Title,
                Font = titleFont,
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 16)
            };

            int titleWidth = TextRenderer.MeasureText(a.Title, titleFont).Width;

            var pill = new PillLabel { Location = new Point(20 + titleWidth + 14, 18), Height = 20 };
            (Color pf, Color pc) = a.Priority switch
            {
                "High" => (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28)),
                "Medium" => (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9)),
                _ => (FloraTheme.NeutralSoft, FloraTheme.NeutralText)
            };
            pill.SetPill(a.Priority.ToUpperInvariant() + " PRIORITY", pf, pc);

            card.Controls.Add(lblName);
            card.Controls.Add(pill);

            // basis
            card.Controls.Add(new Label
            {
                Text = "BASIS  (from the analytics)",
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 50)
            });

            card.Controls.Add(new Label
            {
                Text = a.Basis,
                Font = FloraTheme.Regular(9F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Size = new Size(width - 20 - rightColumn - 20, 66),
                Location = new Point(20, 66)
            });

            // recommendation
            card.Controls.Add(new Label
            {
                Text = "RECOMMENDED ACTION",
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.Primary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 138)
            });

            card.Controls.Add(new Label
            {
                Text = a.Recommendation,
                Font = FloraTheme.Regular(9F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Size = new Size(width - 20 - rightColumn - 20, 56),
                Location = new Point(20, 154)
            });

            // right column: revenue at stake + button
            var divider = new Panel
            {
                BackColor = FloraTheme.Border,
                Size = new Size(1, 170),
                Location = new Point(width - rightColumn, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            var lblStakeCaption = new Label
            {
                Text = a.Key == "payment-followup" ? "MONEY TO COLLECT" : "REVENUE AT STAKE",
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(width - rightColumn + 20, 24)
            };

            var lblStake = new Label
            {
                Text = FloraTheme.Money(a.RevenueAtStake),
                Font = FloraTheme.Heading(17F),
                ForeColor = FloraTheme.Primary,
                AutoSize = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(width - rightColumn + 20, 44)
            };

            var lblTargets = new Label
            {
                Text = $"{a.TargetCount} customer{(a.TargetCount == 1 ? "" : "s")} to contact",
                Font = FloraTheme.Regular(9F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(width - rightColumn + 20, 82)
            };

            var btnView = new RoundedButton
            {
                Text = "View customers",
                Size = new Size(rightColumn - 40, 40),
                Location = new Point(width - rightColumn + 20, 130),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            FloraTheme.StylePrimary(btnView);

            var captured = a;
            btnView.Click += (_, _) =>
            {
                using var dialog = new ActionDetailForm(captured);
                dialog.ShowDialog(this);
            };

            card.Controls.Add(divider);
            card.Controls.Add(lblStakeCaption);
            card.Controls.Add(lblStake);
            card.Controls.Add(lblTargets);
            card.Controls.Add(btnView);

            return card;
        }

        // =========================================================
        // HELPERS
        // =========================================================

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
    }
}
