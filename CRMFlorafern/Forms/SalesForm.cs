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
        private readonly RoundedButton btnVoid = new();
        private readonly Label lblTotalSales = new();
        private readonly Label lblCollected = new();
        private readonly Label lblOutstanding = new();
        private readonly RoundedTextBox txtSearch = new();
        private readonly ComboBox cmbStatus = new();
        private readonly ComboBox cmbPeriod = new();
        private readonly DateTimePicker dtpFrom = new();
        private readonly DateTimePicker dtpTo = new();
        private readonly ComboBox cmbBranch = new();
        private readonly RoundedButton btnClear = new();
        private readonly DataGridView grid = new();

        // Search waits until typing pauses; only the newest request's answer is shown.
        private readonly System.Windows.Forms.Timer _searchDelay = new() { Interval = 350 };
        private int _requestNo;

        // 25 sales per page, loaded from the server one page at a time.
        private readonly PagerBar pager = new();
        private int _page = 1;

        private static readonly string[] Periods =
            { "All time", "Today", "Last 7 days", "This month", "Last 30 days", "This year", "Custom range" };

        public SalesForm(ApiClient api, SessionContext session)
        {
            _api = api;
            _service = new SalesService(api);
            _session = session;

            InitializeUi();

            Load += async (_, _) => await LoadAsync();
            Disposed += (_, _) => _searchDelay.Dispose();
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

            // Owner and Manager only: void the selected sale (enabled for a sale that is not voided yet).
            btnVoid.Text = "Void Sale";
            btnVoid.Size = new Size(120, 40);
            btnVoid.Margin = new Padding(0, 0, 10, 0);
            btnVoid.Enabled = false;
            btnVoid.Visible = CanVoid;
            FloraTheme.StyleDanger(btnVoid);
            btnVoid.Click += BtnVoid_Click;

            var headerButtons = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0)
            };
            headerButtons.Controls.Add(btnVoid);
            headerButtons.Controls.Add(btnNew);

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
            header.Controls.Add(headerButtons, 1, 0);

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
            txtSearch.Margin = new Padding(0, 0, 10, 0);
            txtSearch.TextChanged += (_, _) => { _searchDelay.Stop(); _searchDelay.Start(); };
            _searchDelay.Tick += (_, _) => { _searchDelay.Stop(); FiltersChanged(); };

            StyleFilterCombo(cmbStatus);
            cmbStatus.Items.AddRange(new object[] { "All Status", "Fully Paid", "Partial", "Credit", "Voided" });
            cmbStatus.SelectedIndex = 0;
            cmbStatus.SelectedIndexChanged += (_, _) => FiltersChanged();

            StyleFilterCombo(cmbPeriod);
            cmbPeriod.Items.AddRange(Periods);
            cmbPeriod.SelectedIndex = 0;
            cmbPeriod.SelectedIndexChanged += (_, _) =>
            {
                bool custom = cmbPeriod.SelectedItem as string == "Custom range";
                dtpFrom.Visible = dtpTo.Visible = custom;
                FiltersChanged();
            };

            foreach (var dtp in new[] { dtpFrom, dtpTo })
            {
                dtp.Format = DateTimePickerFormat.Short;
                dtp.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                dtp.Margin = new Padding(0, 0, 10, 0);
                dtp.Visible = false;
                dtp.ValueChanged += (_, _) => FiltersChanged();
            }
            dtpFrom.Value = DateTime.Today.AddDays(-30);
            dtpTo.Value = DateTime.Today;

            // Enterprise Owners/Managers can narrow to one branch (starts at the branch picked in the header).
            StyleFilterCombo(cmbBranch);
            cmbBranch.DisplayMember = nameof(BranchDto.Name);
            cmbBranch.Visible = _session.CanChooseBranch;
            cmbBranch.SelectedIndexChanged += (_, _) => FiltersChanged();

            btnClear.Text = "Clear";
            btnClear.Size = new Size(84, 36);
            btnClear.Anchor = AnchorStyles.Left;
            btnClear.Margin = new Padding(0);
            FloraTheme.StyleSecondary(btnClear);
            btnClear.Click += (_, _) => ClearFilters();

            var toolbar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 56,
                ColumnCount = 7,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));        // search
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F));       // status
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));       // period
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));             // from
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));             // to
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, cmbBranch.Visible ? 170F : 0F));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));             // clear
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            toolbar.Controls.Add(txtSearch, 0, 0);
            toolbar.Controls.Add(cmbStatus, 1, 0);
            toolbar.Controls.Add(cmbPeriod, 2, 0);
            toolbar.Controls.Add(dtpFrom, 3, 0);
            toolbar.Controls.Add(dtpTo, 4, 0);
            toolbar.Controls.Add(cmbBranch, 5, 0);
            toolbar.Controls.Add(btnClear, 6, 0);
            dtpFrom.Width = dtpTo.Width = 110;

            // ---------------- grid ----------------

            BuildGrid();

            var gridCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Radius = 10,
                Padding = new Padding(1, 1, 1, 8)
            };
            gridCard.Controls.Add(grid);
            gridCard.Controls.Add(pager);
            pager.PageRequested += page => { _page = page; _ = LoadAsync(); };

            // Docking: first added = docked last (Fill).
            Controls.Add(gridCard);
            Controls.Add(toolbar);
            Controls.Add(tiles);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        private static void StyleFilterCombo(ComboBox combo)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            combo.Font = FloraTheme.Regular(10F);
            combo.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            combo.Margin = new Padding(0, 0, 10, 0);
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
            grid.Columns.Add(Col(ColItems, "ITEMS", 200, DataGridViewContentAlignment.MiddleLeft, 120));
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
            grid.SelectionChanged += (_, _) => btnVoid.Enabled = Selected() is { IsVoided: false };
        }

        private bool CanVoid => _session.IsOwner || _session.IsManager;

        private SaleListItemDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as SaleListItemDto : null;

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

        /// <summary>The filters as the API expects them.</summary>
        private SalesFilter CurrentFilter()
        {
            var (from, to) = PeriodRange();
            string status = cmbStatus.SelectedItem as string ?? "All Status";

            return new SalesFilter
            {
                From = from,
                To = to,
                Status = status == "All Status" ? null : status,
                BranchId = _session.CanChooseBranch && cmbBranch.Items.Count > 0
                    ? (cmbBranch.SelectedItem is BranchDto { BranchId: > 0 } b ? b.BranchId : null)
                    : _session.ViewBranchId,
                Search = txtSearch.Text
            };
        }

        private (DateTime? From, DateTime? To) PeriodRange()
        {
            DateTime today = DateTime.Today;

            return (cmbPeriod.SelectedItem as string) switch
            {
                "Today" => (today, today),
                "Last 7 days" => (today.AddDays(-6), today),
                "This month" => (new DateTime(today.Year, today.Month, 1), today),
                "Last 30 days" => (today.AddDays(-29), today),
                "This year" => (new DateTime(today.Year, 1, 1), today),
                "Custom range" => (dtpFrom.Value.Date, dtpTo.Value.Date),
                _ => (null, null)
            };
        }

        private bool HasFilters =>
            txtSearch.Text.Trim().Length > 0 || cmbStatus.SelectedIndex > 0 || cmbPeriod.SelectedIndex > 0 ||
            (cmbBranch.Visible && cmbBranch.SelectedIndex > 0);

        private bool _resetting;

        /// <summary>A filter changed: the old page number no longer means anything, so start at page 1.</summary>
        private void FiltersChanged()
        {
            _page = 1;
            _ = LoadAsync();
        }

        private void ClearFilters()
        {
            _resetting = true;   // one reload at the end instead of one per control
            try
            {
                txtSearch.Text = string.Empty;
                _searchDelay.Stop();
                cmbStatus.SelectedIndex = 0;
                cmbPeriod.SelectedIndex = 0;
                if (cmbBranch.Items.Count > 0)
                    cmbBranch.SelectedIndex = 0;
            }
            finally
            {
                _resetting = false;
            }

            FiltersChanged();
        }

        /// <summary>"All branches" plus active branches; starts at the branch picked in the header.</summary>
        private async Task LoadBranchesAsync()
        {
            var result = await new BranchService(_api).GetAllAsync();
            if (this.IsGone() || !result.Success || result.Data == null)
                return;

            cmbBranch.Items.Add(new BranchDto { BranchId = 0, Name = "All branches" });
            foreach (var b in result.Data.Where(b => b.IsActive))
                cmbBranch.Items.Add(b);

            int start = cmbBranch.Items.Cast<BranchDto>().ToList().FindIndex(b => b.BranchId == (_session.ViewBranchId ?? 0));
            cmbBranch.SelectedIndex = Math.Max(0, start);   // raises SelectedIndexChanged, which loads the sales
        }

        private bool _branchesLoaded;

        private async Task LoadAsync()
        {
            if (_resetting || IsDisposed)
                return;

            // The branch list must be in place first, so the first request already uses the header's branch.
            if (_session.CanChooseBranch && !_branchesLoaded)
            {
                _branchesLoaded = true;
                await LoadBranchesAsync();

                if (this.IsGone() || cmbBranch.Items.Count > 0)
                    return;   // selecting the start branch already started the load
            }

            int requestNo = ++_requestNo;
            Cursor = Cursors.WaitCursor;
            lblCount.Text = "Loading" + FloraTheme.Ellipsis;

            try
            {
                var result = await _service.GetPageAsync(CurrentFilter(), _page);

                // Switched to another menu meanwhile (this screen is gone), or a newer filter change started
                // another request: drop this answer.
                if (this.IsGone() || requestNo != _requestNo)
                    return;

                if (!result.Success || result.Data == null)
                {
                    lblCount.Text = "Could not load sales.";

                    MessageBox.Show(
                        this, result.Message, "Unable to load sales",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);

                    return;
                }

                var page = result.Data;

                // The page asked for can be past the end (e.g. after a sale was voided elsewhere): show the last one.
                if (page.Items.Count == 0 && page.TotalCount > 0 && _page > page.TotalPages)
                {
                    _page = page.TotalPages;
                    _ = LoadAsync();
                    return;
                }

                _all = page.Items;

                // The tiles add up every sale that matches the filters, not just this page.
                lblTotalSales.Text = FloraTheme.Money(page.TotalAmount);
                lblCollected.Text = FloraTheme.Money(page.TotalPaid);
                lblOutstanding.Text = FloraTheme.Money(page.TotalOutstanding);

                Populate();

                lblCount.Text = $"{page.TotalCount:N0} transaction{(page.TotalCount == 1 ? "" : "s")}" +
                                (HasFilters ? " match the filters" : "");
                pager.SetState(page.Page, page.TotalPages, page.TotalCount, "transactions");
            }
            finally
            {
                if (requestNo == _requestNo && !this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void Populate()
        {
            var list = _all;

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

            // Voided sales stay in the list, greyed out (they count nowhere).
            if (s.IsVoided)
            {
                string column = grid.Columns[e.ColumnIndex].Name;

                if (column == ColTotal || column == ColPaid)
                {
                    e.Value = FloraTheme.Money(column == ColTotal ? s.TotalAmount : s.AmountPaid);
                    e.FormattingApplied = true;
                }
                else if (column == ColBalance)
                {
                    e.Value = FloraTheme.Dash;
                    e.FormattingApplied = true;
                }

                style.ForeColor = FloraTheme.TextMuted;
                style.SelectionForeColor = FloraTheme.TextMuted;
                return;
            }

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
                    s.IsVoided ? FloraTheme.TextMuted : FloraTheme.Primary, flags | TextFormatFlags.Left);

                TextRenderer.DrawText(
                    g, s.TransactionDate.ToLocalTime().ToString("yyyy-MM-dd"), _fSmall,
                    new Rectangle(r.X + 10, r.Y + 31, r.Width - 16, 16),
                    FloraTheme.TextMuted, flags | TextFormatFlags.Left);
            }
            else if (s.IsVoided)
            {
                var pill = new Rectangle(r.X + (r.Width - 64) / 2, r.Y + 10, 64, 20);
                FloraTheme.DrawPill(g, pill, "voided", FloraTheme.NeutralSoft, FloraTheme.NeutralText, _fPill);

                TextRenderer.DrawText(
                    g, s.VoidedAt?.ToLocalTime().ToString("MMM d") ?? string.Empty, _fSmall,
                    new Rectangle(r.X, r.Y + 32, r.Width, 16),
                    FloraTheme.TextMuted, flags | TextFormatFlags.HorizontalCenter);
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

        private async void BtnVoid_Click(object? sender, EventArgs e)
        {
            if (!CanVoid || Selected() is not { IsVoided: false } sale)
                return;

            using var dialog = new VoidSaleForm(_service, sale);

            if (dialog.ShowDialog(this) == DialogResult.OK)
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
                (s.ManualDiscount > 0m
                    ? $"Discount{(string.IsNullOrEmpty(s.DiscountCode) ? "" : $" ({s.DiscountCode})")}: -{FloraTheme.Money(s.ManualDiscount)}" +
                      $"{(string.IsNullOrEmpty(s.DiscountReason) ? "" : $" - {s.DiscountReason}")}\n"
                    : string.Empty) +
                $"Total: {FloraTheme.Money(s.TotalAmount)}\n" +
                $"Paid ({s.PaymentMethod}): {FloraTheme.Money(s.AmountPaid)}\n" +
                $"Balance: {FloraTheme.Money(s.RemainingBalance)}\n" +
                (s.IsVoided
                    ? $"VOIDED on {s.VoidedAt?.ToLocalTime():MMMM d, yyyy h:mm tt}\nReason: {s.VoidReason}"
                    : $"Status: {s.PaymentStatus}   Points earned: +{s.PointsEarned}"),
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
