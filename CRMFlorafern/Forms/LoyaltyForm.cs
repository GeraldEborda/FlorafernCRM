using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Forms;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CRMFlorafern
{
    /// <summary>
    /// Loyalty &amp; Rewards: Dashboard (points issued/redeemed + customer profiles),
    /// Rewards Management (catalog, Owner/Manager can add/edit/deactivate; any staff member can
    /// redeem an active reward for a customer), and Point History (sales plus reward claims).
    /// Create it with:  new LoyaltyForm(apiClient, sessionContext)
    /// </summary>
    public class LoyaltyForm : Form
    {
        private const int RowHeight = 56;

        private readonly LoyaltyService _service;
        private readonly CustomerService _customerService;
        private readonly SessionContext _session;

        private readonly Font _fSmall = FloraTheme.Regular(8F);
        private readonly Font _fPill = FloraTheme.Bold(7.5F);

        // header
        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly RoundedButton btnDashboard = new();
        private readonly RoundedButton btnRewards = new();
        private readonly RoundedButton btnHistory = new();
        private readonly RoundedButton btnAddReward = new();

        // dashboard tab
        private readonly Panel pageDashboard = new();
        private readonly CardPanel[] _tiles = new CardPanel[4];
        private readonly Label[] _tileValues = new Label[4];
        private readonly CardPanel cardProfiles = new();
        private readonly ScrollListPanel pnlProfiles = new();
        private readonly List<(ListRow Row, Label Caption)> _profileRows = new();

        // rewards tab
        private readonly Panel pageRewards = new();
        private readonly FlowLayoutPanel flowRewards = new();
        private List<LoyaltyRewardDto> _rewards = new();

        // history tab
        private readonly Panel pageHistory = new();
        private readonly DataGridView gridHistory = new();

        private int _tab;

        public LoyaltyForm(ApiClient api, SessionContext session)
        {
            _service = new LoyaltyService(api);
            _customerService = new CustomerService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAllAsync();
        }

        private bool CanManage => _session.CanManageCustomers;

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Loyalty & Rewards";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;

            lblTitle.Text = "Loyalty & Rewards";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblSubtitle.Text = "Every " + FloraTheme.Peso + "100 spent = 1 loyalty point";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;
            lblSubtitle.Location = new Point(2, 46);

            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblSubtitle);

            btnAddReward.Text = "Add Reward";
            btnAddReward.Icon = IconKind.Plus;
            btnAddReward.Size = new Size(140, 40);
            btnAddReward.Anchor = AnchorStyles.Right;
            btnAddReward.Margin = new Padding(0);
            FloraTheme.StylePrimary(btnAddReward);
            btnAddReward.Visible = false;
            btnAddReward.Click += BtnAddReward_Click;

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 78,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            header.Controls.Add(titlePanel, 0, 0);
            header.Controls.Add(btnAddReward, 1, 0);

            // ---- tab toggle ----

            btnDashboard.Text = "Dashboard";
            btnDashboard.Size = new Size(110, 38);
            btnDashboard.Margin = new Padding(0, 0, 8, 0);
            btnDashboard.Click += (_, _) => SetTab(0);

            btnRewards.Text = "Rewards Management";
            btnRewards.Size = new Size(180, 38);
            btnRewards.Margin = new Padding(0, 0, 8, 0);
            btnRewards.Click += (_, _) => SetTab(1);

            btnHistory.Text = "Point History";
            btnHistory.Size = new Size(130, 38);
            btnHistory.Margin = new Padding(0);
            btnHistory.Click += (_, _) => SetTab(2);

            var tabBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 50,
                AutoSize = false,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };
            tabBar.Controls.Add(btnDashboard);
            tabBar.Controls.Add(btnRewards);
            tabBar.Controls.Add(btnHistory);

            // ---- pages ----

            BuildDashboardPage();
            BuildRewardsPage();
            BuildHistoryPage();

            var pages = new Panel { Dock = DockStyle.Fill, BackColor = FloraTheme.SoftBackground };
            pages.Controls.Add(pageDashboard);
            pages.Controls.Add(pageRewards);
            pages.Controls.Add(pageHistory);

            // Docking: first added = docked last (Fill).
            Controls.Add(pages);
            Controls.Add(tabBar);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();

            SetTab(0);
        }

        private void SetTab(int tab)
        {
            _tab = tab;

            pageDashboard.Visible = tab == 0;
            pageRewards.Visible = tab == 1;
            pageHistory.Visible = tab == 2;

            btnAddReward.Visible = tab == 1 && CanManage;

            foreach (var (btn, idx) in new[] { (btnDashboard, 0), (btnRewards, 1), (btnHistory, 2) })
            {
                if (idx == tab) FloraTheme.StylePrimary(btn);
                else FloraTheme.StyleSecondary(btn);
            }
        }

        // ---------------------------------------------------------
        // Dashboard page
        // ---------------------------------------------------------

        private void BuildDashboardPage()
        {
            pageDashboard.Dock = DockStyle.Fill;
            pageDashboard.AutoScroll = true;
            pageDashboard.BackColor = FloraTheme.SoftBackground;

            var captions = new[] { "Total Points Issued", "Points Redeemed", "Active Rewards", "Total Rewards Claimed" };
            var colors = new[] { FloraTheme.Primary, Color.FromArgb(219, 39, 119), FloraTheme.Success, FloraTheme.Warning };

            for (int i = 0; i < 4; i++)
            {
                var tile = new CardPanel { Radius = 10, Padding = new Padding(0, 8, 0, 0) };

                var value = new Label
                {
                    Text = FloraTheme.Dash,
                    Font = FloraTheme.Heading(16F),
                    ForeColor = colors[i],
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Top,
                    Height = 42,
                    UseMnemonic = false
                };

                var caption = new Label
                {
                    Text = captions[i],
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = false,
                    TextAlign = ContentAlignment.TopCenter,
                    Dock = DockStyle.Fill,
                    UseMnemonic = false
                };

                tile.Controls.Add(caption);
                tile.Controls.Add(value);

                _tiles[i] = tile;
                _tileValues[i] = value;
                pageDashboard.Controls.Add(tile);
            }

            cardProfiles.Controls.Add(new Label
            {
                Text = "Customer Loyalty Profiles",
                Font = FloraTheme.Heading(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 14)
            });

            pnlProfiles.Dock = DockStyle.None;
            pnlProfiles.BackColor = Color.White;
            // Layout (not Resize): it runs before the panel sizes its scrollbars, so shrinking the window never
            // leaves a horizontal scrollbar from rows that were still at the old width.
            pnlProfiles.Layout += (_, _) => LayoutProfiles();
            cardProfiles.Controls.Add(pnlProfiles);
            pageDashboard.Controls.Add(cardProfiles);

            // Layout (not Resize), like pnlProfiles: sizing the tiles and card before the page sizes its scrollbars
            // keeps a shrink (e.g. restoring from maximized) from leaving stale page scrollbars.
            pageDashboard.Layout += (_, _) => LayoutDashboard();
        }

        private void LayoutDashboard()
        {
            if (_tiles[3] == null)
                return;

            int w = Math.Max(700, PageKit.UsableWidth(pageDashboard) - 4);
            int tileW = (w - 3 * 16) / 4;

            for (int i = 0; i < 4; i++)
                _tiles[i].SetBounds(i * (tileW + 16), 0, tileW, 88);

            int profileHeight = Math.Max(200, pageDashboard.ClientSize.Height - 88 - 16);
            cardProfiles.SetBounds(0, 88 + 16, w, profileHeight);
            // Inset like the card title so avatars and "396 pts" do not touch the card border.
            pnlProfiles.SetBounds(16, 60, w - 32, profileHeight - 60 - 8);
        }

        // ---------------------------------------------------------
        // Rewards page
        // ---------------------------------------------------------

        private void BuildRewardsPage()
        {
            pageRewards.Dock = DockStyle.Fill;
            pageRewards.BackColor = FloraTheme.SoftBackground;
            pageRewards.Visible = false;

            flowRewards.Dock = DockStyle.Fill;
            flowRewards.AutoScroll = true;
            flowRewards.WrapContents = true;
            flowRewards.FlowDirection = FlowDirection.LeftToRight;
            flowRewards.BackColor = FloraTheme.SoftBackground;

            pageRewards.Controls.Add(flowRewards);
        }

        private CardPanel BuildRewardCard(LoyaltyRewardDto reward)
        {
            var card = new CardPanel
            {
                Size = new Size(320, 212),
                Margin = new Padding(0, 0, 16, 16),
                Radius = 10
            };

            var badge = new Panel { Size = new Size(40, 40), Location = new Point(16, 14), BackColor = Color.White };
            badge.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(reward.IsActive ? FloraTheme.SoftPurple : FloraTheme.NeutralSoft))
                    g.FillEllipse(brush, 0, 0, 39, 39);
                IconPainter.Draw(g, IconKind.Star, new RectangleF(9, 9, 22, 22),
                    reward.IsActive ? FloraTheme.Primary : FloraTheme.NeutralText, 2f);
            };
            card.Controls.Add(badge);

            var pill = new PillLabel { Location = new Point(card.Width - 90, 20), Height = 22 };
            pill.SetPill(reward.IsActive ? "active" : "inactive",
                reward.IsActive ? FloraTheme.SuccessSoft : FloraTheme.NeutralSoft,
                reward.IsActive ? FloraTheme.Success : FloraTheme.NeutralText);
            card.Controls.Add(pill);

            card.Controls.Add(new Label
            {
                Text = reward.Name,
                Font = FloraTheme.Bold(10.5F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Size = new Size(card.Width - 32, 20),
                Location = new Point(16, 62)
            });

            card.Controls.Add(new Label
            {
                Text = $"{reward.PointsRequired:N0} pts required",
                Font = FloraTheme.Bold(8.5F),
                ForeColor = FloraTheme.Primary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(16, 82)
            });

            card.Controls.Add(new Label
            {
                Text = string.IsNullOrWhiteSpace(reward.Description) ? "No description." : reward.Description,
                Font = FloraTheme.Regular(8.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                UseMnemonic = false,
                Size = new Size(card.Width - 32, 32),
                Location = new Point(16, 100)
            });

            if (reward.IsActive)
            {
                var btnRedeem = new RoundedButton
                {
                    Text = "Redeem for customer",
                    Icon = IconKind.Star,
                    Size = new Size(card.Width - 32, 32),
                    Location = new Point(16, 136)
                };
                FloraTheme.StylePrimary(btnRedeem);
                btnRedeem.Click += async (_, _) => await RedeemRewardAsync(reward);
                card.Controls.Add(btnRedeem);
            }

            card.Controls.Add(new Label
            {
                Text = $"Claimed {reward.ClaimedCount:N0} time{(reward.ClaimedCount == 1 ? "" : "s")}",
                Font = FloraTheme.Regular(8F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(16, card.Height - 30)
            });

            if (CanManage)
            {
                var btnEdit = new RoundedButton { Text = "Edit", Size = new Size(70, 30), Location = new Point(card.Width - 168, card.Height - 40) };
                FloraTheme.StyleSecondary(btnEdit);
                btnEdit.Click += async (_, _) => await EditRewardAsync(reward);

                var btnToggle = new RoundedButton
                {
                    Text = reward.IsActive ? "Deactivate" : "Activate",
                    Size = new Size(90, 30),
                    Location = new Point(card.Width - 90 - 8, card.Height - 40)
                };
                if (reward.IsActive) FloraTheme.StyleDanger(btnToggle); else FloraTheme.StyleSecondary(btnToggle);
                btnToggle.Click += async (_, _) => await ToggleRewardAsync(reward);

                card.Controls.Add(btnEdit);
                card.Controls.Add(btnToggle);
            }

            return card;
        }

        // ---------------------------------------------------------
        // History page
        // ---------------------------------------------------------

        private void BuildHistoryPage()
        {
            pageHistory.Dock = DockStyle.Fill;
            pageHistory.BackColor = FloraTheme.SoftBackground;
            pageHistory.Visible = false;

            FloraTheme.StyleGrid(gridHistory);
            gridHistory.Dock = DockStyle.Fill;
            gridHistory.AutoGenerateColumns = false;
            gridHistory.RowTemplate.Height = 40;

            gridHistory.Columns.Add(Col("colCustomer", "CUSTOMER", 140, DataGridViewContentAlignment.MiddleLeft));
            gridHistory.Columns.Add(Col("colTxn", "TRANSACTION", 100, DataGridViewContentAlignment.MiddleLeft));
            gridHistory.Columns.Add(Col("colType", "TYPE", 90, DataGridViewContentAlignment.MiddleCenter));
            gridHistory.Columns.Add(Col("colPoints", "POINTS", 80, DataGridViewContentAlignment.MiddleRight));
            gridHistory.Columns.Add(Col("colDate", "DATE", 90, DataGridViewContentAlignment.MiddleLeft));

            gridHistory.CellFormatting += (s, e) =>
            {
                if (e.ColumnIndex != 2 || e.RowIndex < 0 || e.CellStyle == null) return;
                bool earned = string.Equals(e.Value?.ToString(), "earned", StringComparison.OrdinalIgnoreCase);
                e.CellStyle.ForeColor = earned ? FloraTheme.Success : FloraTheme.Danger;
            };

            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(1, 1, 1, 8) };
            card.Controls.Add(gridHistory);
            pageHistory.Controls.Add(card);
        }

        private static DataGridViewTextBoxColumn Col(
            string name, string header, float weight, DataGridViewContentAlignment align)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                MinimumWidth = 70,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            col.DefaultCellStyle.Alignment = align;
            col.HeaderCell.Style.Alignment = align;

            return col;
        }

        // =========================================================
        // LOAD
        // =========================================================

        private async Task LoadAllAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                await Task.WhenAll(LoadDashboardAsync(), LoadRewardsAsync(), LoadHistoryAsync());

                if (!this.IsGone())
                    LayoutDashboard();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private async Task LoadDashboardAsync()
        {
            var result = await _service.GetSummaryAsync();

            if (this.IsGone())
                return;

            if (!result.Success || result.Data == null)
            {
                MessageBox.Show(this, result.Message, "Unable to load loyalty data",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var s = result.Data;

            _tileValues[0].Text = s.TotalPointsIssued.ToString("N0");
            _tileValues[1].Text = s.PointsRedeemed.ToString("N0");
            _tileValues[2].Text = s.ActiveRewards.ToString("N0");
            _tileValues[3].Text = s.TotalRewardsClaimed.ToString("N0");

            FillProfiles(s.Profiles);
        }

        private void FillProfiles(List<LoyaltyProfileDto> profiles)
        {
            pnlProfiles.SuspendLayout();

            foreach (Control c in pnlProfiles.Controls.Cast<Control>().ToList())
            {
                pnlProfiles.Controls.Remove(c);
                c.Dispose();
            }

            _profileRows.Clear();
            pnlProfiles.ScrollToTop();

            if (profiles.Count == 0)
            {
                pnlProfiles.Controls.Add(new Label
                {
                    Text = "No customers with loyalty activity yet.",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(4, 8)
                });
            }

            foreach (var p in profiles)
            {
                var row = new ListRow
                {
                    LeadText = Initials(p.CustomerName),
                    LeadRound = true,
                    LeadFill = FloraTheme.SoftPurple,
                    LeadFore = FloraTheme.Primary,
                    Title = p.CustomerName,
                    Subtitle = FloraTheme.Money(p.TotalSpent) + " total spent",
                    RightText = $"{p.CurrentPoints:N0} pts",
                    RightColor = FloraTheme.Primary,
                    Progress = (float)(p.ProgressPercent / 100.0)
                };

                var caption = new Label
                {
                    Text = p.ProgressLabel,
                    Font = FloraTheme.Regular(7.5F),
                    ForeColor = p.MaxTier ? FloraTheme.Success : FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false
                };

                pnlProfiles.Controls.Add(row);
                pnlProfiles.Controls.Add(caption);
                caption.BringToFront();
                _profileRows.Add((row, caption));
            }

            LayoutProfiles();
            pnlProfiles.ResumeLayout();
        }

        /// <summary>
        /// Places the profile rows at the list's content width (clear of the vertical scrollbar),
        /// keeping the current scroll position. Runs after a fill and on every layout of the list (e.g. resize).
        /// </summary>
        private void LayoutProfiles()
        {
            int width = Math.Max(300, pnlProfiles.ContentWidth);
            int top = pnlProfiles.ContentTop;

            for (int i = 0; i < _profileRows.Count; i++)
            {
                var (row, caption) = _profileRows[i];
                int y = top + i * (RowHeight + 2);

                row.SetBounds(0, y, width, RowHeight);
                caption.Location = new Point(Math.Min(width - 170, width - caption.PreferredWidth), y + RowHeight - 14);
            }
        }

        private static string Initials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            string f = parts[0].Substring(0, 1);
            string l = parts.Length > 1 ? parts[^1].Substring(0, 1) : string.Empty;
            return (f + l).ToUpperInvariant();
        }

        private async Task LoadRewardsAsync()
        {
            var result = await _service.GetRewardsAsync();

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Unable to load rewards",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _rewards = result.Data ?? new List<LoyaltyRewardDto>();

            flowRewards.SuspendLayout();
            flowRewards.Controls.Clear();

            btnAddReward.Visible = _tab == 1 && CanManage;

            if (_rewards.Count == 0)
            {
                flowRewards.Controls.Add(new Label
                {
                    Text = "No rewards yet.",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false,
                    Margin = new Padding(4, 20, 0, 0)
                });
            }
            else
            {
                foreach (var r in _rewards)
                    flowRewards.Controls.Add(BuildRewardCard(r));
            }

            flowRewards.ResumeLayout();
        }

        private async Task LoadHistoryAsync()
        {
            var result = await _service.GetHistoryAsync();

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Unable to load point history",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            gridHistory.Rows.Clear();

            foreach (var h in result.Data ?? new List<LoyaltyHistoryItemDto>())
            {
                int index = gridHistory.Rows.Add(
                    h.CustomerName,
                    h.TransactionReference,
                    h.Type,
                    (h.Type == "earned" ? "+" : "") + h.Points.ToString("N0"),
                    h.Date.ToLocalTime().ToString("yyyy-MM-dd"));

                gridHistory.Rows[index].Cells[1].Style.ForeColor = FloraTheme.Primary;
            }

            gridHistory.ClearSelection();
        }

        // =========================================================
        // ACTIONS
        // =========================================================

        private async void BtnAddReward_Click(object? sender, EventArgs e)
        {
            using var dialog = new RewardEditForm(_service);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadRewardsAsync();
        }

        private async Task EditRewardAsync(LoyaltyRewardDto reward)
        {
            using var dialog = new RewardEditForm(_service, reward);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadRewardsAsync();
        }

        private async Task RedeemRewardAsync(LoyaltyRewardDto reward)
        {
            using var dialog = new RedeemRewardForm(_service, _customerService, reward);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await Task.WhenAll(LoadRewardsAsync(), LoadDashboardAsync(), LoadHistoryAsync());
        }

        private async Task ToggleRewardAsync(LoyaltyRewardDto reward)
        {
            bool deactivating = reward.IsActive;

            if (deactivating)
            {
                var confirm = MessageBox.Show(
                    this,
                    $"Deactivate \"{reward.Name}\"?\n\nIt will no longer count toward customer progress bars.",
                    "Deactivate reward",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            var result = await _service.SetActiveAsync(reward.LoyaltyRewardId, !deactivating);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Unable to update reward",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await Task.WhenAll(LoadRewardsAsync(), LoadDashboardAsync());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fSmall.Dispose();
                _fPill.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
