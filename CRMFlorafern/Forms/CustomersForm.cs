using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Loyalty;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Customer Management screen.
    ///
    /// Create it with:  new CustomersForm(apiClient, sessionContext)
    /// Subscribe to NewSaleRequested in MainForm to open the New Sale screen.
    /// </summary>
    public class CustomersForm : Form
    {
        private const string ColCustomer = "colCustomer";
        private const string ColContact = "colContact";
        private const string ColPurchases = "colPurchases";
        private const string ColSpent = "colSpent";
        private const string ColTier = "colTier";
        private const string ColPoints = "colPoints";
        private const string ColBalance = "colBalance";
        private const string ColStatus = "colStatus";
        private const string ColActions = "colActions";

        private readonly CustomerService _service;
        private readonly SessionContext _session;

        private List<CustomerListItemDto> _all = new();
        private int _pendingSelectId;

        /// <summary>Raised when the user clicks "+ Sale" for a customer.</summary>
        public event Action<CustomerListItemDto>? NewSaleRequested;

        /// <summary>Reloads the list from the API (used after a sale changed points / balance).</summary>
        public Task ReloadAsync() => LoadCustomersAsync();

        // Fonts used while painting cells
        private readonly Font _fName = FloraTheme.Bold(9.5F);
        private readonly Font _fBody = FloraTheme.Regular(9F);
        private readonly Font _fSmall = FloraTheme.Regular(8F);
        private readonly Font _fAvatar = FloraTheme.Bold(8.5F);
        private readonly Font _fPill = FloraTheme.Bold(7.5F);
        private readonly Font _fAction = FloraTheme.Bold(8F);

        // Controls
        private readonly Label lblTitle = new();
        private readonly Label lblCount = new();
        private readonly RoundedButton btnAdd = new();
        private readonly RoundedTextBox txtSearch = new();
        private readonly ComboBox cmbStatus = new();
        private readonly ComboBox cmbTier = new();
        private readonly ComboBox cmbLastPurchase = new();
        private readonly RoundedButton btnClear = new();

        // Search waits until typing pauses; only the newest request's answer is shown.
        private readonly System.Windows.Forms.Timer _searchDelay = new() { Interval = 350 };
        private int _requestNo;
        private bool _resetting;

        // 25 customers per page, loaded from the server one page at a time.
        private readonly PagerBar pager = new();
        private int _page = 1;
        private readonly DataGridView grid = new();

        public CustomersForm(ApiClient api, SessionContext session)
        {
            _service = new CustomerService(api);
            _session = session;

            InitializeUi();

            Load += async (_, _) => await LoadCustomersAsync();
            Disposed += (_, _) => _searchDelay.Dispose();
        }

        // =========================================================
        // UI
        // =========================================================

        private void InitializeUi()
        {
            SuspendLayout();

            Text = "Florafern CRM - Customers";
            BackColor = FloraTheme.SoftBackground;
            ForeColor = FloraTheme.TextDark;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.F5)
                    _ = LoadCustomersAsync();
            };

            // ---------------- Header ----------------

            lblTitle.Text = "Customer Management";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblCount.Text = "Loading customers" + FloraTheme.Ellipsis;
            lblCount.ForeColor = FloraTheme.TextMuted;
            lblCount.AutoSize = true;
            lblCount.UseMnemonic = false;
            lblCount.Location = new Point(2, 46);

            var titlePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblCount);

            btnAdd.Text = "Add Customer";
            btnAdd.Icon = IconKind.Plus;
            btnAdd.Size = new Size(164, 40);
            btnAdd.Anchor = AnchorStyles.Right;
            btnAdd.Margin = new Padding(0);
            FloraTheme.StylePrimary(btnAdd);
            btnAdd.Click += BtnAdd_Click;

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
            header.Controls.Add(btnAdd, 1, 0);

            // ---------------- Toolbar ----------------

            txtSearch.Icon = IconKind.Search;
            txtSearch.PlaceholderText = "Search by name, email, or phone" + FloraTheme.Ellipsis;
            txtSearch.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtSearch.Margin = new Padding(0, 0, 10, 0);
            txtSearch.TextChanged += (_, _) => { _searchDelay.Stop(); _searchDelay.Start(); };
            _searchDelay.Tick += (_, _) => { _searchDelay.Stop(); FiltersChanged(); };

            StyleFilterCombo(cmbStatus);
            cmbStatus.Items.AddRange(new object[] { "All Status", "Active", "Inactive" });
            cmbStatus.SelectedIndex = 0;
            cmbStatus.SelectedIndexChanged += (_, _) => FiltersChanged();

            // Loyalty tier by lifetime spend (Bronze / Silver / Gold / Platinum).
            StyleFilterCombo(cmbTier);
            cmbTier.Items.Add("All Tiers");
            cmbTier.Items.AddRange(LoyaltyTiers.All);
            cmbTier.SelectedIndex = 0;
            cmbTier.SelectedIndexChanged += (_, _) => FiltersChanged();

            StyleFilterCombo(cmbLastPurchase);
            cmbLastPurchase.Items.Add("Any last purchase");
            foreach (var (_, label) in LastPurchaseOptions.All)
                cmbLastPurchase.Items.Add(label);
            cmbLastPurchase.SelectedIndex = 0;
            cmbLastPurchase.SelectedIndexChanged += (_, _) => FiltersChanged();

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
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // search
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F));  // status
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F));  // tier
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));  // last purchase
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));        // clear
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            toolbar.Controls.Add(txtSearch, 0, 0);
            toolbar.Controls.Add(cmbStatus, 1, 0);
            toolbar.Controls.Add(cmbTier, 2, 0);
            toolbar.Controls.Add(cmbLastPurchase, 3, 0);
            toolbar.Controls.Add(btnClear, 4, 0);

            // ---------------- Grid inside a rounded card ----------------

            BuildGrid();

            var gridCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Radius = 10,
                Padding = new Padding(1, 1, 1, 8)
            };
            gridCard.Controls.Add(grid);
            gridCard.Controls.Add(pager);
            pager.PageRequested += page => { _page = page; _ = LoadCustomersAsync(); };

            // Docking: first added = docked last (Fill).
            Controls.Add(gridCard);
            Controls.Add(toolbar);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildGrid()
        {
            FloraTheme.StyleGrid(grid);

            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 58;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;

            grid.Columns.Add(TextColumn(ColCustomer, "CUSTOMER", 200, DataGridViewContentAlignment.MiddleLeft, 160));
            grid.Columns.Add(TextColumn(ColContact, "CONTACT", 190, DataGridViewContentAlignment.MiddleLeft, 150));
            grid.Columns.Add(TextColumn(ColPurchases, "PURCHASES", 90, DataGridViewContentAlignment.MiddleRight, 115));
            grid.Columns.Add(TextColumn(ColSpent, "SPENT", 90, DataGridViewContentAlignment.MiddleRight, 90));
            grid.Columns.Add(TextColumn(ColTier, "TIER", 70, DataGridViewContentAlignment.MiddleCenter, 80));
            grid.Columns.Add(TextColumn(ColPoints, "POINTS", 80, DataGridViewContentAlignment.MiddleRight, 80));
            grid.Columns.Add(TextColumn(ColBalance, "BALANCE", 90, DataGridViewContentAlignment.MiddleRight, 90));
            grid.Columns.Add(TextColumn(ColStatus, "STATUS", 80, DataGridViewContentAlignment.MiddleCenter, 90));

            var actions = new DataGridViewTextBoxColumn
            {
                Name = ColActions,
                HeaderText = "ACTIONS",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = _session.CanManageCustomers ? 184 : 136,
                MinimumWidth = 120,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            actions.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.Columns.Add(actions);

            grid.CellPainting += Grid_CellPainting;
            grid.CellFormatting += Grid_CellFormatting;
            grid.CellMouseClick += Grid_CellMouseClick;
            grid.CellMouseMove += Grid_CellMouseMove;
            grid.CellMouseLeave += (_, _) => grid.Cursor = Cursors.Default;
            grid.CellDoubleClick += Grid_CellDoubleClick;
        }

        private static DataGridViewTextBoxColumn TextColumn(
            string name,
            string header,
            float fillWeight,
            DataGridViewContentAlignment align,
            int minWidth)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = fillWeight,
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

        private static void StyleFilterCombo(ComboBox combo)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            combo.Font = FloraTheme.Regular(10F);
            combo.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            combo.Margin = new Padding(0, 0, 10, 0);
        }

        /// <summary>The filters as the API expects them.</summary>
        private CustomerFilter CurrentFilter()
        {
            int lastPurchase = cmbLastPurchase.SelectedIndex;   // 0 = any

            return new CustomerFilter
            {
                Status = cmbStatus.SelectedIndex > 0 ? cmbStatus.SelectedItem as string : null,
                Tier = cmbTier.SelectedIndex > 0 ? cmbTier.SelectedItem as string : null,
                LastPurchase = lastPurchase > 0 ? LastPurchaseOptions.All[lastPurchase - 1].Value : null,
                Search = txtSearch.Text
            };
        }

        private bool HasFilters =>
            txtSearch.Text.Trim().Length > 0 || cmbStatus.SelectedIndex > 0 ||
            cmbTier.SelectedIndex > 0 || cmbLastPurchase.SelectedIndex > 0;

        /// <summary>A filter changed: the old page number no longer means anything, so start at page 1.</summary>
        private void FiltersChanged()
        {
            _page = 1;
            _ = LoadCustomersAsync();
        }

        private void ClearFilters()
        {
            _resetting = true;   // one reload at the end instead of one per control
            try
            {
                txtSearch.Text = string.Empty;
                _searchDelay.Stop();
                cmbStatus.SelectedIndex = 0;
                cmbTier.SelectedIndex = 0;
                cmbLastPurchase.SelectedIndex = 0;
            }
            finally
            {
                _resetting = false;
            }

            FiltersChanged();
        }

        private async Task LoadCustomersAsync()
        {
            if (_resetting || IsDisposed)
                return;

            int requestNo = ++_requestNo;
            Cursor = Cursors.WaitCursor;
            lblCount.Text = "Loading customers" + FloraTheme.Ellipsis;

            try
            {
                // After adding or editing a customer, jump to the page they are on.
                var result = await _service.GetPageAsync(CurrentFilter(), _page,
                    _pendingSelectId > 0 ? _pendingSelectId : null);

                // The user switched menus while this was loading: this screen is gone.
                if (this.IsGone())
                    return;

                // A newer filter change started another request; drop this older answer.
                if (requestNo != _requestNo)
                    return;

                if (!result.Success || result.Data == null)
                {
                    lblCount.Text = "Could not load customers.";

                    MessageBox.Show(
                        this,
                        result.Message,
                        "Unable to load customers",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);

                    return;
                }

                var page = result.Data;
                _page = page.Page;   // may differ when jumping to a customer

                // The page asked for can be past the end (e.g. after deleting the last customer on it).
                if (page.Items.Count == 0 && page.TotalCount > 0 && _page > page.TotalPages)
                {
                    _page = page.TotalPages;
                    _ = LoadCustomersAsync();
                    return;
                }

                _all = page.Items;
                Populate(_all);

                lblCount.Text = $"{page.TotalCount:N0} customer{(page.TotalCount == 1 ? "" : "s")}" +
                                (HasFilters ? " match the filters" : "");
                pager.SetState(page.Page, page.TotalPages, page.TotalCount, "customers");

                if (_pendingSelectId > 0)
                {
                    SelectCustomer(_pendingSelectId);
                    _pendingSelectId = 0;
                }
            }
            finally
            {
                if (requestNo == _requestNo && !this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void Populate(List<CustomerListItemDto> list)
        {
            grid.SuspendLayout();
            grid.Rows.Clear();

            foreach (var c in list)
            {
                int index = grid.Rows.Add(
                    c.FullName,
                    c.ContactNumber,
                    c.PurchaseCount,
                    c.TotalSpent,
                    c.LoyaltyTier,
                    c.LoyaltyPoints,
                    c.OutstandingBalance,
                    c.IsActive ? "active" : "inactive");

                grid.Rows[index].Tag = c;
            }

            grid.ClearSelection();
            grid.ResumeLayout();
        }

        private void SelectCustomer(int customerId)
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.Tag is CustomerListItemDto c && c.CustomerId == customerId)
                {
                    row.Selected = true;
                    grid.CurrentCell = row.Cells[ColCustomer];
                    return;
                }
            }
        }

        // =========================================================
        // CELL FORMATTING (text + colors)
        // =========================================================

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Rows[e.RowIndex].Tag is not CustomerListItemDto c)
                return;

            var style = e.CellStyle;
            if (style == null)
                return;

            switch (grid.Columns[e.ColumnIndex].Name)
            {
                case ColSpent:
                    e.Value = FloraTheme.Money(c.TotalSpent);
                    e.FormattingApplied = true;
                    break;

                case ColTier:
                    style.Font = _fName;
                    style.ForeColor = c.LoyaltyTier switch
                    {
                        LoyaltyTiers.Platinum => Color.FromArgb(79, 70, 229),
                        LoyaltyTiers.Gold => Color.FromArgb(180, 120, 10),
                        LoyaltyTiers.Silver => Color.FromArgb(100, 116, 139),
                        _ => Color.FromArgb(160, 90, 45)
                    };
                    break;

                case ColPoints:
                    e.Value = $"{c.LoyaltyPoints:N0} pts";
                    style.ForeColor = FloraTheme.Primary;
                    style.Font = _fName;
                    e.FormattingApplied = true;
                    break;

                case ColBalance:
                    if (c.OutstandingBalance > 0)
                    {
                        e.Value = FloraTheme.Money(c.OutstandingBalance);
                        style.ForeColor = FloraTheme.Warning;
                        style.Font = _fName;
                    }
                    else
                    {
                        e.Value = FloraTheme.Dash;
                        style.ForeColor = FloraTheme.TextMuted;
                    }
                    e.FormattingApplied = true;
                    break;
            }
        }

        // =========================================================
        // CUSTOM CELL PAINTING (avatar, two-line cells, status pill, action pills)
        // =========================================================

        private (Rectangle View, Rectangle Edit, Rectangle Sale) ActionRects(Size cell)
        {
            const int h = 26;
            const int gap = 6;

            int y = (cell.Height - h) / 2;
            int x = 8;

            var view = new Rectangle(x, y, 46, h);
            x += 46 + gap;

            Rectangle edit = Rectangle.Empty;

            if (_session.CanManageCustomers)
            {
                edit = new Rectangle(x, y, 44, h);
                x += 44 + gap;
            }

            var sale = new Rectangle(x, y, 62, h);

            return (view, edit, sale);
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            string col = grid.Columns[e.ColumnIndex].Name;

            if (col != ColCustomer && col != ColContact && col != ColPurchases &&
                col != ColStatus && col != ColActions)
            {
                return;
            }

            if (grid.Rows[e.RowIndex].Tag is not CustomerListItemDto c)
                return;

            Graphics? g = e.Graphics;
            if (g == null)
                return;

            // Background, selection and borders - but not the text.
            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);

            Rectangle r = e.CellBounds;

            const TextFormatFlags left =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            const TextFormatFlags right =
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            switch (col)
            {
                case ColCustomer:
                    {
                        int d = 36;
                        var avatar = new Rectangle(r.X + 10, r.Y + (r.Height - d) / 2, d, d);

                        var old = g.SmoothingMode;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var brush = new SolidBrush(FloraTheme.SoftPurple))
                            g.FillEllipse(brush, avatar);
                        g.SmoothingMode = old;

                        TextRenderer.DrawText(
                            g, c.Initials, _fAvatar, avatar, FloraTheme.Primary,
                            TextFormatFlags.HorizontalCenter |
                            TextFormatFlags.VerticalCenter |
                            TextFormatFlags.NoPadding);

                        int tx = avatar.Right + 12;
                        int w = Math.Max(10, r.Right - tx - 6);

                        TextRenderer.DrawText(
                            g, c.FullName, _fName,
                            new Rectangle(tx, r.Y + 10, w, 20),
                            FloraTheme.TextDark, left);

                        TextRenderer.DrawText(
                            g, $"Customer #{c.CustomerId}", _fSmall,
                            new Rectangle(tx, r.Y + 30, w, 16),
                            FloraTheme.TextMuted, left);
                        break;
                    }

                case ColContact:
                    {
                        int w = Math.Max(10, r.Width - 16);

                        TextRenderer.DrawText(
                            g,
                            string.IsNullOrWhiteSpace(c.ContactNumber) ? FloraTheme.Dash : c.ContactNumber,
                            _fBody,
                            new Rectangle(r.X + 8, r.Y + 10, w, 20),
                            FloraTheme.TextDark, left);

                        TextRenderer.DrawText(
                            g,
                            string.IsNullOrWhiteSpace(c.Email) ? FloraTheme.Dash : c.Email,
                            _fSmall,
                            new Rectangle(r.X + 8, r.Y + 30, w, 16),
                            FloraTheme.TextMuted, left);
                        break;
                    }

                case ColPurchases:
                    {
                        int w = Math.Max(10, r.Width - 16);

                        TextRenderer.DrawText(
                            g, c.PurchaseCount.ToString(), _fName,
                            new Rectangle(r.X + 4, r.Y + 10, w, 20),
                            FloraTheme.TextDark, right);

                        string last = c.LastPurchaseDate.HasValue
                            ? "Last: " + c.LastPurchaseDate.Value.ToString("yyyy-MM-dd")
                            : "No purchases yet";

                        TextRenderer.DrawText(
                            g, last, _fSmall,
                            new Rectangle(r.X + 4, r.Y + 30, w, 16),
                            FloraTheme.TextMuted, right);
                        break;
                    }

                case ColStatus:
                    {
                        var pill = new Rectangle(
                            r.X + (r.Width - 66) / 2,
                            r.Y + (r.Height - 22) / 2,
                            66, 22);

                        FloraTheme.DrawPill(
                            g, pill,
                            c.IsActive ? "active" : "inactive",
                            c.IsActive ? FloraTheme.SuccessSoft : FloraTheme.NeutralSoft,
                            c.IsActive ? FloraTheme.Success : FloraTheme.NeutralText,
                            _fPill);
                        break;
                    }

                case ColActions:
                    {
                        var (view, edit, sale) = ActionRects(r.Size);

                        view.Offset(r.Location);
                        FloraTheme.DrawPill(
                            g, view, "View",
                            Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217), _fAction);

                        if (!edit.IsEmpty)
                        {
                            edit.Offset(r.Location);
                            FloraTheme.DrawPill(
                                g, edit, "Edit",
                                Color.FromArgb(240, 240, 244), Color.FromArgb(75, 75, 92), _fAction);
                        }

                        sale.Offset(r.Location);
                        FloraTheme.DrawPill(
                            g, sale, "+ Sale",
                            Color.FromArgb(220, 252, 231), Color.FromArgb(22, 120, 60), _fAction);
                        break;
                    }
            }

            e.Handled = true;
        }

        // =========================================================
        // MOUSE (action pills)
        // =========================================================

        private void Grid_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 ||
                grid.Columns[e.ColumnIndex].Name != ColActions)
            {
                grid.Cursor = Cursors.Default;
                return;
            }

            var (view, edit, sale) = ActionRects(
                grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size);

            bool over =
                view.Contains(e.Location) ||
                (!edit.IsEmpty && edit.Contains(e.Location)) ||
                sale.Contains(e.Location);

            grid.Cursor = over ? Cursors.Hand : Cursors.Default;
        }

        private async void Grid_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Columns[e.ColumnIndex].Name != ColActions)
                return;

            if (grid.Rows[e.RowIndex].Tag is not CustomerListItemDto customer)
                return;

            var (view, edit, sale) = ActionRects(
                grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size);

            if (view.Contains(e.Location))
                await OpenProfileAsync(customer);
            else if (!edit.IsEmpty && edit.Contains(e.Location))
                await OpenEditAsync(customer);
            else if (sale.Contains(e.Location))
                RequestSale(customer);
        }

        private async void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            // The action pills handle their own clicks.
            if (grid.Columns[e.ColumnIndex].Name == ColActions)
                return;

            if (grid.Rows[e.RowIndex].Tag is CustomerListItemDto customer)
                await OpenProfileAsync(customer);
        }

        // =========================================================
        // ACTIONS
        // =========================================================

        private async void BtnAdd_Click(object? sender, EventArgs e)
        {
            using var dialog = new CustomerEditForm(_service);

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _pendingSelectId = dialog.SavedCustomerId;
                await LoadCustomersAsync();
            }
            else if (dialog.ExistingCustomerId is int existingId)
            {
                // The number was already on file: go to that customer and open their record instead.
                _pendingSelectId = existingId;
                await LoadCustomersAsync();

                if (this.IsGone())
                    return;

                if (_all.FirstOrDefault(c => c.CustomerId == existingId) is CustomerListItemDto existing)
                {
                    await OpenProfileAsync(existing);
                }
                else
                {
                    // Hidden by the current filters: still show the record (as the Dashboard does).
                    using var profile = new CustomerProfileForm(_service, _session, existingId);
                    profile.ShowDialog(this);
                }
            }
        }

        private async Task OpenProfileAsync(CustomerListItemDto customer)
        {
            using var dialog = new CustomerProfileForm(_service, _session, customer.CustomerId);

            dialog.ShowDialog(this);

            if (dialog.Changed)
            {
                _pendingSelectId = customer.CustomerId;
                await LoadCustomersAsync();
            }

            if (dialog.NewSaleRequested && !this.IsGone())
                RequestSale(customer);
        }

        private async Task OpenEditAsync(CustomerListItemDto customer)
        {
            if (!_session.CanManageCustomers)
                return;

            var result = await _service.GetAsync(customer.CustomerId);

            if (this.IsGone())
                return;

            if (!result.Success || result.Data == null)
            {
                MessageBox.Show(
                    this,
                    string.IsNullOrWhiteSpace(result.Message)
                        ? "Unable to load the customer."
                        : result.Message,
                    "Unable to edit customer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            using var dialog = new CustomerEditForm(_service, result.Data);

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _pendingSelectId = customer.CustomerId;
                await LoadCustomersAsync();
            }
        }

        private void RequestSale(CustomerListItemDto customer)
        {
            if (!customer.IsActive)
            {
                MessageBox.Show(
                    this,
                    "This customer is inactive.\n\nReactivate them from their profile before recording a sale.",
                    "Inactive customer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            if (NewSaleRequested == null)
            {
                MessageBox.Show(
                    this,
                    "The New Sale screen will be added in the next step.",
                    "New Sale",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            NewSaleRequested.Invoke(customer);
        }

        // =========================================================
        // DISPOSE
        // =========================================================

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fName.Dispose();
                _fBody.Dispose();
                _fSmall.Dispose();
                _fAvatar.Dispose();
                _fPill.Dispose();
                _fAction.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
