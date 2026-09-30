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
    /// Credit &amp; Balances: outstanding accounts, Pay / Settle (Owner &amp; Manager only), and history.
    /// Create it with:  new CreditBalancesForm(apiClient, sessionContext)
    /// </summary>
    public class CreditBalancesForm : Form
    {
        private const string ColCustomer = "colCustomer";
        private const string ColPurchase = "colPurchase";
        private const string ColPaid = "colPaid";
        private const string ColBalance = "colBalance";
        private const string ColStatus = "colStatus";
        private const string ColActions = "colActions";

        private readonly CreditService _service;
        private readonly SessionContext _session;

        private List<CreditAccountDto> _accounts = new();
        private CreditAccountDto? _selected;

        private readonly Font _fName = FloraTheme.Bold(9.5F);
        private readonly Font _fSmall = FloraTheme.Regular(8F);
        private readonly Font _fPill = FloraTheme.Bold(7.5F);
        private readonly Font _fAction = FloraTheme.Bold(8F);

        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly CardPanel[] _tiles = new CardPanel[4];
        private readonly Label[] _tileValues = new Label[4];

        private readonly Label lblNotice = new();
        private readonly CardPanel cardAccounts = new();
        private readonly DataGridView grid = new();
        private readonly CardPanel cardHistory = new();
        private readonly Panel pnlHistory = new();

        public CreditBalancesForm(ApiClient api, SessionContext session)
        {
            _service = new CreditService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private bool CanManage => _session.CanManageCustomers;

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Credit & Balances";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;

            lblTitle.Text = "Credit & Balances";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblSubtitle.Text = "Track outstanding balances and payment history";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;
            lblSubtitle.Location = new Point(2, 46);

            var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Color.Transparent };
            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSubtitle);

            var tiles = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 88,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < 4; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var captions = new[] { "Total Outstanding", "Total Collected", "Overdue Accounts", "Customers with Balance" };
            var colors = new[] { FloraTheme.Warning, FloraTheme.Success, FloraTheme.Danger, FloraTheme.Primary };
            var margins = new[]
            {
                new Padding(0, 0, 8, 8), new Padding(4, 0, 4, 8),
                new Padding(4, 0, 4, 8), new Padding(8, 0, 0, 8)
            };

            for (int i = 0; i < 4; i++)
            {
                var tile = new CardPanel { Dock = DockStyle.Fill, Margin = margins[i], Radius = 10, Padding = new Padding(0, 8, 0, 0) };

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
                tiles.Controls.Add(tile, i, 0);
            }

            // ---- Florist notice ----

            lblNotice.Visible = !CanManage;
            lblNotice.Dock = DockStyle.Top;
            lblNotice.Height = 34;
            lblNotice.Text = "  You can view balances, but only managers and owners can adjust or settle them.";
            lblNotice.BackColor = Color.FromArgb(254, 243, 199);
            lblNotice.ForeColor = Color.FromArgb(146, 64, 14);
            lblNotice.TextAlign = ContentAlignment.MiddleLeft;
            lblNotice.Margin = new Padding(0, 0, 0, 12);
            lblNotice.UseMnemonic = false;

            // ---- split: accounts (left) + history (right) ----

            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            BuildGrid();
            cardAccounts.Dock = DockStyle.Fill;
            cardAccounts.Margin = new Padding(0, 0, 8, 0);
            cardAccounts.Padding = new Padding(1, 1, 1, 8);
            cardAccounts.Controls.Add(grid);

            BuildHistoryPanel();
            cardHistory.Dock = DockStyle.Fill;
            cardHistory.Margin = new Padding(8, 0, 0, 0);

            split.Controls.Add(cardAccounts, 0, 0);
            split.Controls.Add(cardHistory, 1, 0);

            // Docking: first added = docked last (Fill).
            Controls.Add(split);
            Controls.Add(lblNotice);
            Controls.Add(tiles);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildGrid()
        {
            FloraTheme.StyleGrid(grid);

            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 60;

            grid.Columns.Add(Col(ColCustomer, "CUSTOMER", 140, DataGridViewContentAlignment.MiddleLeft, 150));
            grid.Columns.Add(Col(ColPurchase, "PURCHASE", 80, DataGridViewContentAlignment.MiddleRight, 90));
            grid.Columns.Add(Col(ColPaid, "PAID", 80, DataGridViewContentAlignment.MiddleRight, 90));
            grid.Columns.Add(Col(ColBalance, "BALANCE", 90, DataGridViewContentAlignment.MiddleRight, 95));
            grid.Columns.Add(Col(ColStatus, "STATUS", 70, DataGridViewContentAlignment.MiddleCenter, 90));

            var actions = new DataGridViewTextBoxColumn
            {
                Name = ColActions,
                HeaderText = "ACTIONS",
                Width = CanManage ? 150 : 20,
                MinimumWidth = CanManage ? 120 : 10,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                Visible = CanManage
            };
            grid.Columns.Add(actions);

            grid.CellPainting += Grid_CellPainting;
            grid.CellMouseClick += Grid_CellMouseClick;
            grid.CellMouseMove += Grid_CellMouseMove;
            grid.CellMouseLeave += (_, _) => grid.Cursor = Cursors.Default;
            grid.SelectionChanged += Grid_SelectionChanged;
        }

        private static DataGridViewTextBoxColumn Col(
            string name, string header, float weight, DataGridViewContentAlignment align, int minWidth)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                MinimumWidth = minWidth,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            col.DefaultCellStyle.Alignment = align;
            col.HeaderCell.Style.Alignment = align;

            return col;
        }

        private void BuildHistoryPanel()
        {
            pnlHistory.Dock = DockStyle.Fill;
            pnlHistory.AutoScroll = true;
            pnlHistory.BackColor = Color.White;
            cardHistory.Controls.Add(pnlHistory);

            ShowNoSelection();
        }

        private void ShowNoSelection()
        {
            pnlHistory.Controls.Clear();

            pnlHistory.Controls.Add(new Label
            {
                Text = "Select a record",
                Font = FloraTheme.Bold(10F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 16)
            });

            pnlHistory.Controls.Add(new Label
            {
                Text = "Click a row in Outstanding Accounts to view its history.",
                ForeColor = FloraTheme.TextMuted,
                Font = FloraTheme.Regular(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 40)
            });
        }

        // =========================================================
        // LOAD
        // =========================================================

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetSummaryAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load balances",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var summary = result.Data;

                _tileValues[0].Text = FloraTheme.Money(summary.TotalOutstanding);
                _tileValues[1].Text = FloraTheme.Money(summary.TotalCollected);
                _tileValues[2].Text = summary.OverdueAccounts.ToString("N0");
                _tileValues[3].Text = summary.CustomersWithBalance.ToString("N0");

                _accounts = summary.Accounts;
                Populate();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void Populate()
        {
            int keepId = _selected?.CustomerId ?? 0;

            grid.SuspendLayout();
            grid.Rows.Clear();

            foreach (var a in _accounts)
            {
                // ✅ FIX: Format currency values here during population, not in CellPainting
                int index = grid.Rows.Add(
                    a.IsActive ? a.CustomerName : a.CustomerName + " (inactive)",
                    FloraTheme.Money(a.TotalPurchased),  // ✅ Format currency
                    FloraTheme.Money(a.TotalPaid),       // ✅ Format currency
                    FloraTheme.Money(a.Balance),         // ✅ Format currency
                    a.Status,
                    string.Empty);
                grid.Rows[index].Tag = a;
            }

            grid.ClearSelection();
            grid.ResumeLayout();

            if (_accounts.Count == 0)
            {
                _selected = null;
                ShowNoSelection();
            }
            else if (keepId > 0)
            {
                SelectAccount(keepId);
            }
        }

        private void SelectAccount(int customerId)
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.Tag is CreditAccountDto a && a.CustomerId == customerId)
                {
                    row.Selected = true;
                    grid.CurrentCell = row.Cells[ColCustomer];
                    return;
                }
            }

            _selected = null;
            ShowNoSelection();
        }

        // =========================================================
        // CELL FORMATTING + PAINTING
        // =========================================================

        private static Rectangle ActionRects(Size cell, out Rectangle pay, out Rectangle settle)
        {
            const int h = 26, w = 58, gap = 6;
            int y = (cell.Height - h) / 2;
            pay = new Rectangle(8, y, w, h);
            settle = new Rectangle(8 + w + gap, y, w, h);
            return Rectangle.Union(pay, settle);
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Rows[e.RowIndex].Tag is not CreditAccountDto a)
                return;

            string col = grid.Columns[e.ColumnIndex].Name;

            // ✅ FIX: Only apply styling, not value assignment (values already formatted in Populate())
            if (col == ColPurchase || col == ColPaid || col == ColBalance)
            {
                e.CellStyle!.Font = col == ColBalance ? _fName : _fSmall;

                if (col == ColBalance)
                    e.CellStyle.ForeColor = FloraTheme.Warning;

                return;
            }

            if (col != ColStatus && col != ColActions)
                return;

            Graphics? g = e.Graphics;
            if (g == null)
                return;

            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);

            Rectangle r = e.CellBounds;

            if (col == ColStatus)
            {
                bool overdue = a.Status == "overdue";

                FloraTheme.DrawPill(
                    g, new Rectangle(r.X + (r.Width - 64) / 2, r.Y + (r.Height - 22) / 2, 64, 22),
                    a.Status,
                    overdue ? Color.FromArgb(254, 226, 226) : FloraTheme.SuccessSoft,
                    overdue ? Color.FromArgb(185, 28, 28) : FloraTheme.Success,
                    _fPill);
            }
            else if (CanManage)
            {
                var union = ActionRects(r.Size, out var pay, out var settle);
                pay.Offset(r.Location);
                settle.Offset(r.Location);

                FloraTheme.DrawPill(g, pay, "Pay", FloraTheme.SoftPurple, FloraTheme.Primary, _fAction);
                FloraTheme.DrawPill(g, settle, "Settle", FloraTheme.SuccessSoft, FloraTheme.Success, _fAction);
            }

            e.Handled = true;
        }

        private void Grid_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (!CanManage || e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != ColActions)
            {
                grid.Cursor = Cursors.Default;
                return;
            }

            var union = ActionRects(grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size, out _, out _);
            grid.Cursor = union.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        private async void Grid_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (!CanManage || e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Columns[e.ColumnIndex].Name != ColActions)
                return;

            if (grid.Rows[e.RowIndex].Tag is not CreditAccountDto account)
                return;

            var size = grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size;
            ActionRects(size, out var pay, out var settle);

            if (pay.Contains(e.Location))
                await OpenPaymentAsync(account, settleMode: false);
            else if (settle.Contains(e.Location))
                await OpenPaymentAsync(account, settleMode: true);
        }

        private async Task OpenPaymentAsync(CreditAccountDto account, bool settleMode)
        {
            // Recorded at the branch picked in the header (like a new sale); null = the user's own branch.
            using var dialog = new RecordPaymentForm(_service, account, settleMode, _session.ViewBranchId);

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            // The payment is saved: hand over the Acknowledgement Receipt (print / save as PDF).
            if (dialog.Receipt != null)
            {
                using var receipt = new PaymentReceiptForm(dialog.Receipt, justRecorded: true);
                receipt.ShowDialog(this);
            }

            _selected = account;
            await LoadAsync();
        }

        /// <summary>"Receipt" in the history: shows a past payment's receipt again, to reprint or save it.</summary>
        private async Task ReprintReceiptAsync(int creditPaymentId)
        {
            var result = await _service.GetReceiptAsync(creditPaymentId);

            if (this.IsGone())
                return;

            if (!result.Success || result.Data == null)
            {
                MessageBox.Show(this, result.Message, "Unable to open the receipt",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var receipt = new PaymentReceiptForm(result.Data, justRecorded: false);
            receipt.ShowDialog(this);
        }

        // =========================================================
        // HISTORY PANEL
        // =========================================================

        private async void Grid_SelectionChanged(object? sender, EventArgs e)
        {
            if (grid.SelectedRows.Count == 0)
                return;

            if (grid.SelectedRows[0].Tag is not CreditAccountDto a)
                return;

            _selected = a;
            await ShowHistoryAsync(a);
        }

        private async Task ShowHistoryAsync(CreditAccountDto account)
        {
            var result = await _service.GetHistoryAsync(account.CustomerId);

            if (this.IsGone())
                return;

            pnlHistory.SuspendLayout();
            pnlHistory.Controls.Clear();

            pnlHistory.Controls.Add(new Label
            {
                Text = account.CustomerName,
                Font = FloraTheme.Bold(11F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 16)
            });

            pnlHistory.Controls.Add(new Label
            {
                Text = "Outstanding",
                Font = FloraTheme.Regular(8F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 44)
            });

            pnlHistory.Controls.Add(new Label
            {
                Text = FloraTheme.Money(account.Balance),
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.Warning,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 60)
            });

            var pill = new PillLabel { Location = new Point(220, 66), Height = 22 };
            bool overdue = account.Status == "overdue";
            pill.SetPill(account.Status,
                overdue ? Color.FromArgb(254, 226, 226) : FloraTheme.SuccessSoft,
                overdue ? Color.FromArgb(185, 28, 28) : FloraTheme.Success);
            pnlHistory.Controls.Add(pill);

            pnlHistory.Controls.Add(new Panel
            {
                Location = new Point(20, 96),
                Size = new Size(pnlHistory.Width - 40, 1),
                BackColor = FloraTheme.Border
            });

            pnlHistory.Controls.Add(new Label
            {
                Text = "ADJUSTMENT HISTORY",
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 110)
            });

            int y = 132;

            if (!result.Success || result.Data == null || result.Data.Items.Count == 0)
            {
                pnlHistory.Controls.Add(new Label
                {
                    Text = "No payments recorded yet.",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(20, y)
                });
            }
            else
            {
                foreach (var item in result.Data.Items)
                {
                    var kind = new Label
                    {
                        Text = item.Kind == "Settle" ? "Settled in full" : "Payment",
                        Font = FloraTheme.Bold(9F),
                        ForeColor = FloraTheme.TextDark,
                        AutoSize = true,
                        UseMnemonic = false,
                        Location = new Point(20, y)
                    };
                    pnlHistory.Controls.Add(kind);

                    // Opens this payment's receipt again, to reprint it or save it as PDF.
                    var link = new Label
                    {
                        Text = "Receipt",
                        Font = _fAction,
                        ForeColor = FloraTheme.Primary,
                        Cursor = Cursors.Hand,
                        AutoSize = true,
                        UseMnemonic = false,
                        Location = new Point(20 + kind.PreferredWidth + 6, y + 1)
                    };

                    int paymentId = item.CreditPaymentId;
                    link.Click += async (_, _) => await ReprintReceiptAsync(paymentId);
                    pnlHistory.Controls.Add(link);

                    pnlHistory.Controls.Add(new Label
                    {
                        Text = FloraTheme.Money(item.Amount),
                        Font = FloraTheme.Bold(9F),
                        ForeColor = FloraTheme.Success,
                        AutoSize = true,
                        UseMnemonic = false,
                        TextAlign = ContentAlignment.TopRight,
                        Location = new Point(pnlHistory.Width - 120, y)
                    });

                    y += 20;

                    string note = string.IsNullOrWhiteSpace(item.Note) ? string.Empty : $"{item.Note} " + FloraTheme.Bullet + " ";

                    pnlHistory.Controls.Add(new Label
                    {
                        Text = $"{item.Date.ToLocalTime():yyyy-MM-dd} {FloraTheme.Bullet} {note}Balance: {FloraTheme.Money(item.BalanceAfter)}",
                        Font = FloraTheme.Regular(8F),
                        ForeColor = FloraTheme.TextMuted,
                        AutoSize = false,
                        Size = new Size(pnlHistory.Width - 40, 16),
                        UseMnemonic = false,
                        Location = new Point(20, y)
                    });

                    y += 26;
                }
            }

            pnlHistory.ResumeLayout();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fName.Dispose();
                _fSmall.Dispose();
                _fPill.Dispose();
                _fAction.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}