using System;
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
    /// Audit Logs (read-only): sign-ins, sales, customer edits, staff and plan changes.
    /// Owner: their shop. Super Admin: every shop, with a shop filter.
    /// </summary>
    public class AuditLogsForm : Form
    {
        private sealed record Option(string Label, string? Value)
        {
            public override string ToString() => Label;
        }

        private sealed record ShopOption(string Label, int? TenantId)
        {
            public override string ToString() => Label;
        }

        private readonly AuditService _service;
        private readonly AdminService _admin;
        private readonly SessionContext _session;

        private readonly DateTimePicker dtpFrom = new();
        private readonly DateTimePicker dtpTo = new();
        private readonly ComboBox cmbAction = new();
        private readonly ComboBox cmbShop = new();
        private readonly RoundedTextBox txtSearch = new();
        private readonly Label lblCount = new();

        // 25 entries per page, loaded from the server one page at a time.
        private readonly PagerBar pager = new();
        private int _page = 1;
        private readonly DataGridView grid;

        public AuditLogsForm(ApiClient api, SessionContext session)
        {
            _service = new AuditService(api);
            _admin = new AdminService(api);
            _session = session;

            grid = _session.IsSuperAdmin
                ? PageKit.Grid(("WHEN", 18), ("SHOP", 14), ("USER", 16), ("ACTION", 14), ("DETAILS", 38))
                : PageKit.Grid(("WHEN", 19), ("USER", 18), ("ACTION", 15), ("DETAILS", 48));

            BuildUi();

            Load += async (_, _) =>
            {
                if (_session.IsSuperAdmin)
                    await LoadShopsAsync();

                await LoadAsync();
            };
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Audit Logs");

            var btnRefresh = PageKit.Button("Refresh", 110, primary: true);
            btnRefresh.Click += async (_, _) => { _page = 1; await LoadAsync(); };   // new filters: start at page 1

            // ---- filter bar ----

            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 60,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            dtpFrom.Format = dtpTo.Format = DateTimePickerFormat.Short;
            dtpFrom.Value = DateTime.Today.AddDays(-30);
            dtpTo.Value = DateTime.Today;
            dtpFrom.Width = dtpTo.Width = 120;

            cmbAction.Items.Add(new Option("All actions", null));
            foreach (var a in AuditActions.All)
                cmbAction.Items.Add(new Option(AuditActions.Label(a), a));
            cmbAction.SelectedIndex = 0;
            StyleCombo(cmbAction, 190);

            StyleCombo(cmbShop, 190);
            cmbShop.Items.Add(new ShopOption("All shops", null));
            cmbShop.SelectedIndex = 0;

            txtSearch.Width = 220;
            txtSearch.PlaceholderText = "Search user or details";
            txtSearch.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    _page = 1;
                    await LoadAsync();
                }
            };

            bar.Controls.Add(Labeled("From", dtpFrom));
            bar.Controls.Add(Labeled("To", dtpTo));
            bar.Controls.Add(Labeled("Action", cmbAction));
            if (_session.IsSuperAdmin)
                bar.Controls.Add(Labeled("Shop", cmbShop));
            bar.Controls.Add(Labeled("Search", txtSearch));

            lblCount.ForeColor = FloraTheme.TextMuted;
            lblCount.AutoSize = true;

            var countBar = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Color.Transparent };
            lblCount.Location = new Point(2, 4);
            countBar.Controls.Add(lblCount);

            grid.RowTemplate.Height = 40;
            grid.Columns[grid.Columns.Count - 1].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.CellFormatting += Grid_CellFormatting;

            // Docking: first added = docked last (Fill).
            var card = PageKit.Card("ACTIVITY", grid);
            card.Controls.Add(pager);   // bottom of the card, under the grid
            pager.PageRequested += async page => { _page = page; await LoadAsync(); };
            Controls.Add(card);
            Controls.Add(countBar);
            Controls.Add(bar);
            Controls.Add(PageKit.Header("Audit Logs",
                _session.IsSuperAdmin ? "Who did what, across every shop" : "Who did what in your shop",
                btnRefresh));

            ResumeLayout(false);
            PerformLayout();
        }

        private static Panel Labeled(string caption, Control control)
        {
            var panel = new Panel { Width = control.Width + 12, Height = 56, Margin = new Padding(0, 0, 4, 0) };

            panel.Controls.Add(new Label
            {
                Text = caption,
                Font = FloraTheme.Bold(8F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(0, 2)
            });

            control.Location = new Point(0, 22);
            panel.Controls.Add(control);
            return panel;
        }

        private static void StyleCombo(ComboBox combo, int width)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            combo.Font = FloraTheme.Regular(9.5F);
            combo.Width = width;
        }

        private async Task LoadShopsAsync()
        {
            var shops = await _admin.GetShopsAsync();
            if (this.IsGone() || !shops.Success || shops.Data == null)
                return;

            foreach (var s in shops.Data.OrderBy(s => s.Name))
                cmbShop.Items.Add(new ShopOption(s.Name, s.TenantId));
        }

        private async Task LoadAsync()
        {
            if (this.IsGone())
                return;

            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show(this, "The end date must be on or after the start date.", "Audit Logs",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetPageAsync(
                    dtpFrom.Value.Date,
                    dtpTo.Value.Date,
                    (cmbAction.SelectedItem as Option)?.Value,
                    txtSearch.Text,
                    _session.IsSuperAdmin ? (cmbShop.SelectedItem as ShopOption)?.TenantId : null,
                    _page);

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load the audit log",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var page = result.Data;
                grid.Rows.Clear();

                foreach (var a in page.Items)
                {
                    object[] cells = _session.IsSuperAdmin
                        ? new object[] { When(a), string.IsNullOrEmpty(a.TenantName) ? "Platform" : a.TenantName, a.UserName, a.ActionLabel, a.Details }
                        : new object[] { When(a), a.UserName, a.ActionLabel, a.Details };

                    int i = grid.Rows.Add(cells);
                    grid.Rows[i].Tag = a;
                }

                grid.ClearSelection();

                lblCount.Text = page.TotalCount == 0
                    ? "No activity matches these filters."
                    : $"{page.TotalCount:N0} entr{(page.TotalCount == 1 ? "y" : "ies")}, newest first";
                pager.SetState(page.Page, page.TotalPages, page.TotalCount, "entries");
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private static string When(AuditLogDto a) => a.CreatedAt.ToLocalTime().ToString("MMM d, yyyy  h:mm tt");

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not AuditLogDto a)
                return;

            int actionCol = _session.IsSuperAdmin ? 3 : 2;

            if (e.ColumnIndex == actionCol)
            {
                e.CellStyle.Font = FloraTheme.Bold(8.5F);
                e.CellStyle.ForeColor = a.Action == AuditActions.LoginFailed ? FloraTheme.Danger : FloraTheme.Primary;
            }

            if (e.ColumnIndex == 0)
                e.CellStyle.ForeColor = FloraTheme.TextMuted;
        }
    }
}
