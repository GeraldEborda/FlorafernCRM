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
    /// Sales Transactions: history of all sales + "New Sale" button.
    /// Place in: CRMFlorafern.winforms/Forms/SalesForm.cs  (replaces the old SalesForm.cs completely)
    /// Create it with:  new SalesForm(apiClient, sessionContext)
    /// </summary>
    public class SalesForm : Form
    {
        private const string ColTxn = "colTxn";
        private const string ColCustomer = "colCustomer";
        private const string ColItems = "colItems";
        private const string ColTotal = "colTotal";
        private const string ColPaid = "colPaid";
        private const string ColBalance = "colBalance";
        private const string ColStatus = "colStatus";
        private const string ColMethod = "colMethod";
        private const string ColBranch = "colBranch";

        private readonly ApiClient _api;
        private readonly SalesService _service;
        private readonly SessionContext _session;

        private List<SaleListItemDto> _all = new();

        private readonly Font _fBold = FloraTheme.Bold(9.5F);
        private readonly Font _fSmall = FloraTheme.Regular(8F);
        private readonly Font _fPill = FloraTheme.Bold(7.5F);

        private readonly Label lblTitle = new();
        private readonly Label lblCount = new();
        private readonly RoundedButton btnNew = new();
        private readonly Label lblTotalSales = new();
        private readonly Label lblCollected = new();
        private readonly Label lblOutstanding = new();
        private readonly RoundedTextBox txtSearch = new();
        private readonly ComboBox cmbStatus = new();
        private readonly DataGridView grid = new();

        public SalesForm(ApiClient api, SessionContext session)
        {
            _api = api;
            _service = new SalesService(api);
            _session = session;

            InitializeUi();

            Load += async (_, _) => await LoadAsync();
        }

        // =========================================================
        // UI
        // =========================================================

        private void InitializeUi()
        {
            SuspendLayout();

            Text = "Florafern CRM - Sales Transactions";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.F5)
                    _ = LoadAsync();
            };

            // ---------------- header ----------------

            lblTitle.Text = "Sales Transactions";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblCount.Text = "Loading" + FloraTheme.Ellipsis;
            lblCount.ForeColor = FloraTheme.TextMuted;
            lblCount.AutoSize = true;
            lblCount.UseMnemonic = false;
            lblCount.Location = new Point(2, 46);

            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblCount);

            btnNew.Text = "New Sale";
            btnNew.Icon = IconKind.Plus;
            btnNew.Size = new Size(140, 40);
            btnNew.Anchor = AnchorStyles.Right;
            btnNew.Margin = new Padding(0);
            FloraTheme.StylePrimary(btnNew);
            btnNew.Click += BtnNew_Click;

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
            header.Controls.Add(btnNew, 1, 0);

            // ---------------- summary tiles ----------------

            var tiles = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 88,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent
            };

            for (int i = 0; i < 3; i++)
                tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

            tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            tiles.Controls.Add(MakeTile(lblTotalSales, "Total Sales", FloraTheme.PrimaryDark, new Padding(0, 0, 8, 10)), 0, 0);
            tiles.Controls.Add(MakeTile(lblCollected, "Amount Collected", FloraTheme.Success, new Padding(4, 0, 4, 10)), 1, 0);
            tiles.Controls.Add(MakeTile(lblOutstanding, "Outstanding", FloraTheme.Warning, new Padding(8, 0, 0, 10)), 2, 0);

            // ---------------- toolbar ----------------

            txtSearch.Icon = IconKind.Search;
            txtSearch.PlaceholderText = "Search by customer or transaction ID" + FloraTheme.Ellipsis;
            txtSearch.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtSearch.Margin = new Padding(0, 0, 12, 0);
            txtSearch.TextChanged += (_, _) => ApplyFilter();

            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FlatStyle = FlatStyle.Flat;
            cmbStatus.BackColor = Color.White;
            cmbStatus.Font = FloraTheme.Regular(10F);
            cmbStatus.Items.AddRange(new object[] { "All Status", "Fully Paid", "Partial", "Credit" });
            cmbStatus.SelectedIndex = 0;
            cmbStatus.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cmbStatus.Margin = new Padding(0);
            cmbStatus.SelectedIndexChanged += (_, _) => ApplyFilter();

            var toolbar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 56,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            toolbar.Controls.Add(txtSearch, 0, 0);
            toolbar.Controls.Add(cmbStatus, 1, 0);

            // ---------------- grid ----------------

            BuildGrid();

            var gridCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Radius = 10,
                Padding = new Padding(1, 1, 1, 8)
            };
            gridCard.Controls.Add(grid);

            // Docking: first added = docked last (Fill).
            Controls.Add(gridCard);
            Controls.Add(toolbar);
            Controls.Add(tiles);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        private static CardPanel MakeTile(Label value, string caption, Color valueColor, Padding margin)
        {
            var tile = new CardPanel
            {
                Dock = DockStyle.Fill,
                Margin = margin,
                Radius = 10
            };

            value.Text = FloraTheme.Dash;
            value.Font = FloraTheme.Heading(17F);
            value.ForeColor = valueColor;
            value.AutoSize = false;
            value.TextAlign = ContentAlignment.MiddleCenter;
            value.Dock = DockStyle.Top;
            value.Height = 44;
            value.UseMnemonic = false;

            var lblCaption = new Label
            {
                Text = caption,
                ForeColor = FloraTheme.TextMuted,
                Font = FloraTheme.Regular(9F),
                AutoSize = false,
                TextAlign = ContentAlignment.TopCenter,
                Dock = DockStyle.Fill,
                UseMnemonic = false
            };

            // Fill added first (docked last), Top second.
            tile.Controls.Add(lblCaption);
            tile.Controls.Add(value);
            tile.Padding = new Padding(0, 8, 0, 0);

            return tile;
        }

        private void BuildGrid()
        {
            FloraTheme.StyleGrid(grid);

            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 58;

            grid.Columns.Add(Col(ColTxn, "TRANSACTION", 110, DataGridViewContentAlignment.MiddleLeft, 130));
            grid.Columns.Add(Col(ColCustomer, "CUSTOMER", 120, DataGridViewContentAlignment.MiddleLeft, 130));
            grid.Columns.Add(Col(ColItems, "ITEMS", 200, DataGridViewContentAlignment.MiddleLeft, 160));
            grid.Columns.Add(Col(ColTotal, "TOTAL", 70, DataGridViewContentAlignment.MiddleRight, 85));
            grid.Columns.Add(Col(ColPaid, "PAID", 70, DataGridViewContentAlignment.MiddleRight, 85));
            grid.Columns.Add(Col(ColBalance, "BALANCE", 70, DataGridViewContentAlignment.MiddleRight, 85));
            grid.Columns.Add(Col(ColStatus, "STATUS", 70, DataGridViewContentAlignment.MiddleCenter, 90));
            grid.Columns.Add(Col(ColMethod, "PAYMENT", 70, DataGridViewContentAlignment.MiddleLeft, 85));

            // Only Enterprise shops have more than one branch.
            var branchCol = Col(ColBranch, "BRANCH", 80, DataGridViewContentAlignment.MiddleLeft, 100);
            branchCol.Visible = _session.Has(Feature.Branching);
            grid.Columns.Add(branchCol);

            grid.CellPainting += Grid_CellPainting;
            grid.CellFormatting += Grid_CellFormatting;
            grid.CellDoubleClick += Grid_CellDoubleClick;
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
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            };

            col.DefaultCellStyle.Alignment = align;
            col.HeaderCell.Style.Alignment = align;

            return col;
        }

        // =========================================================
        // LOAD + FILTER
        // =========================================================

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;
            lblCount.Text = "Loading" + FloraTheme.Ellipsis;

            try
            {
                var result = await _service.GetAllAsync(_session.ViewBranchId);

                if (!result.Success)
                {
                    lblCount.Text = "Could not load sales.";

                    MessageBox.Show(
                        this, result.Message, "Unable to load sales",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);

                    return;
                }

                _all = result.Data ?? new List<SaleListItemDto>();

                lblTotalSales.Text = FloraTheme.Money(_all.Sum(s => s.TotalAmount));
                lblCollected.Text = FloraTheme.Money(_all.Sum(s => s.AmountPaid));
                lblOutstanding.Text = FloraTheme.Money(_all.Sum(s => s.RemainingBalance));

                ApplyFilter();
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void ApplyFilter()
        {
            string term = txtSearch.Text.Trim();
            string status = cmbStatus.SelectedItem?.ToString() ?? "All Status";

            IEnumerable<SaleListItemDto> query = _all;

            if (status != "All Status")
                query = query.Where(s => string.Equals(s.PaymentStatus, status, StringComparison.OrdinalIgnoreCase));

            if (term.Length > 0)
            {
                query = query.Where(s =>
                    s.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    s.Reference.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    s.SalesTransactionId.ToString().Contains(term));
            }

            var list = query.ToList();

            grid.SuspendLayout();
            grid.Rows.Clear();

            foreach (var s in list)
            {
                int index = grid.Rows.Add(
                    s.Reference,
                    s.CustomerName,
                    s.Items,
                    s.TotalAmount,
                    s.AmountPaid,
                    s.RemainingBalance,
                    s.PaymentStatus,
                    s.PaymentMethod,
                    s.BranchName);

                grid.Rows[index].Tag = s;
            }

            grid.ClearSelection();
            grid.ResumeLayout();

            lblCount.Text = $"{list.Count} transaction{(list.Count == 1 ? "" : "s")}";
        }

        // =========================================================
        // CELL FORMATTING + PAINTING
        // =========================================================

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Rows[e.RowIndex].Tag is not SaleListItemDto s)
                return;

            var style = e.CellStyle;
            if (style == null)
                return;

            switch (grid.Columns[e.ColumnIndex].Name)
            {
                case ColCustomer:
                    style.Font = _fBold;
                    break;

                case ColTotal:
                    e.Value = FloraTheme.Money(s.TotalAmount);
                    style.Font = _fBold;
                    e.FormattingApplied = true;
                    break;

                case ColPaid:
                    e.Value = FloraTheme.Money(s.AmountPaid);
                    style.ForeColor = FloraTheme.Success;
                    e.FormattingApplied = true;
                    break;

                case ColBalance:
                    if (s.RemainingBalance > 0m)
                    {
                        e.Value = FloraTheme.Money(s.RemainingBalance);
                        style.ForeColor = FloraTheme.Warning;
                        style.Font = _fBold;
                    }
                    else
                    {
                        e.Value = FloraTheme.Dash;
                        style.ForeColor = FloraTheme.TextMuted;
                    }
                    e.FormattingApplied = true;
                    break;

                case ColItems:
                case ColMethod:
                case ColBranch:
                    style.ForeColor = FloraTheme.TextMuted;
                    break;
            }
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            string col = grid.Columns[e.ColumnIndex].Name;

            if (col != ColTxn && col != ColStatus)
                return;

            if (grid.Rows[e.RowIndex].Tag is not SaleListItemDto s)
                return;

            Graphics? g = e.Graphics;
            if (g == null)
                return;

            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);

            Rectangle r = e.CellBounds;

            const TextFormatFlags flags =
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            if (col == ColTxn)
            {
                TextRenderer.DrawText(
                    g, s.Reference, _fBold,
                    new Rectangle(r.X + 10, r.Y + 11, r.Width - 16, 20),
                    FloraTheme.Primary, flags | TextFormatFlags.Left);

                TextRenderer.DrawText(
                    g, s.TransactionDate.ToLocalTime().ToString("yyyy-MM-dd"), _fSmall,
                    new Rectangle(r.X + 10, r.Y + 31, r.Width - 16, 16),
                    FloraTheme.TextMuted, flags | TextFormatFlags.Left);
            }
            else
            {
                (Color fill, Color fore, string text) = StatusStyle(s.PaymentStatus);

                var pill = new Rectangle(r.X + (r.Width - 64) / 2, r.Y + 10, 64, 20);
                FloraTheme.DrawPill(g, pill, text, fill, fore, _fPill);

                TextRenderer.DrawText(
                    g, $"+{s.PointsEarned} pts", _fSmall,
                    new Rectangle(r.X, r.Y + 32, r.Width, 16),
                    FloraTheme.Primary, flags | TextFormatFlags.HorizontalCenter);
            }

            e.Handled = true;
        }

        private static (Color Fill, Color Fore, string Text) StatusStyle(string status)
        {
            string s = (status ?? string.Empty).ToLowerInvariant();

            if (s.Contains("partial"))
                return (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9), "partial");

            if (s.Contains("credit"))
                return (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28), "credit");

            return (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 120, 60), "paid");
        }

        // =========================================================
        // ACTIONS
        // =========================================================

        private async void BtnNew_Click(object? sender, EventArgs e)
        {
            using var dialog = new NewSaleForm(_api, _session);
            dialog.ShowDialog(this);

            if (dialog.SaleCompleted)
                await LoadAsync();
        }

        private void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            if (grid.Rows[e.RowIndex].Tag is not SaleListItemDto s)
                return;

            string items = string.Join(Environment.NewLine, s.Items.Split(", ", StringSplitOptions.RemoveEmptyEntries));

            MessageBox.Show(
                this,
                $"{s.Reference}    {s.TransactionDate.ToLocalTime():MMMM d, yyyy h:mm tt}\n" +
                $"Customer: {s.CustomerName}\n\n" +
                $"{items}\n\n" +
                $"Subtotal: {FloraTheme.Money(s.Subtotal)}\n" +
                (s.Discount > 0m ? $"Points discount: -{FloraTheme.Money(s.Discount)}\n" : string.Empty) +
                $"Total: {FloraTheme.Money(s.TotalAmount)}\n" +
                $"Paid ({s.PaymentMethod}): {FloraTheme.Money(s.AmountPaid)}\n" +
                $"Balance: {FloraTheme.Money(s.RemainingBalance)}\n" +
                $"Status: {s.PaymentStatus}   Points earned: +{s.PointsEarned}",
                "Sale details",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fBold.Dispose();
                _fSmall.Dispose();
                _fPill.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
