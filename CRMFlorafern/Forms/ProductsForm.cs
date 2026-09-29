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
    /// Products: the shop's catalog used by New Sale. Owner and Manager can add products, edit names
    /// and prices, and (de)activate them. Inactive products are hidden from New Sale but kept for history.
    /// </summary>
    public class ProductsForm : Form
    {
        private static readonly string[] Filters = { "Active", "Inactive", "All" };

        private readonly ProductService _service;
        private readonly SessionContext _session;
        private List<ProductDto> _all = new();

        private readonly ChipPicker chipFilter = new(Filters, 400);
        private readonly RoundedTextBox txtSearch = new();
        private readonly DataGridView grid = PageKit.Grid(("CODE", 16), ("PRODUCT", 50), ("PRICE", 17), ("STATUS", 17));

        private readonly RoundedButton btnEdit = PageKit.Button("Edit", 90);
        private readonly RoundedButton btnToggle = PageKit.Button("Deactivate", 120);

        public ProductsForm(ApiClient api, SessionContext session)
        {
            _service = new ProductService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private bool CanManage => _session.IsOwner || _session.IsManager;

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Products");

            var btnNew = PageKit.Button("New Product", 150, primary: true, icon: IconKind.Plus);
            btnNew.Visible = CanManage;
            btnNew.Click += async (_, _) => await EditAsync(null);

            chipFilter.SingleSelect = true;
            chipFilter.BackColor = FloraTheme.SoftBackground;
            chipFilter.SelectValue("Active");
            chipFilter.Location = new Point(0, 4);
            chipFilter.SelectionChanged += (_, _) => ApplyFilter();

            txtSearch.Width = 260;
            txtSearch.PlaceholderText = "Search code or name";
            txtSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            txtSearch.TextChanged += (_, _) => ApplyFilter();

            var filterBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Color.Transparent };
            filterBar.Controls.Add(chipFilter);
            filterBar.Controls.Add(txtSearch);
            filterBar.Resize += (_, _) => txtSearch.Location = new Point(filterBar.Width - txtSearch.Width, 2);

            btnEdit.Click += async (_, _) => { if (Selected() is ProductDto p) await EditAsync(p); };
            btnToggle.Click += async (_, _) => await ToggleAsync();

            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += (_, _) => UpdateButtons();
            grid.CellDoubleClick += async (_, e) =>
            {
                if (CanManage && e.RowIndex >= 0 && Selected() is ProductDto p)
                    await EditAsync(p);
            };

            var buttons = CanManage ? new Control[] { btnEdit, btnToggle } : Array.Empty<Control>();

            Controls.Add(PageKit.Card("CATALOG", grid, buttons));
            Controls.Add(filterBar);
            Controls.Add(PageKit.Header("Products", "The flowers and items your shop sells", btnNew));

            ResumeLayout(false);
            PerformLayout();
        }

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetAllAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load products",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _all = result.Data;
                ApplyFilter();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void ApplyFilter()
        {
            int? keep = Selected()?.ProductId;
            string filter = chipFilter.SelectedValue;
            string search = txtSearch.Text.Trim();

            IEnumerable<ProductDto> query = filter switch
            {
                "Active" => _all.Where(p => p.IsActive),
                "Inactive" => _all.Where(p => !p.IsActive),
                _ => _all
            };

            if (search.Length > 0)
            {
                query = query.Where(p =>
                    p.ProductCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.ProductName.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            grid.Rows.Clear();

            foreach (var p in query)
            {
                int i = grid.Rows.Add(p.ProductCode, p.ProductName, FloraTheme.Money(p.UnitPrice), p.IsActive ? "Active" : "Inactive");
                grid.Rows[i].Tag = p;
                grid.Rows[i].Selected = p.ProductId == keep;
            }

            if (keep == null)
                grid.ClearSelection();

            UpdateButtons();
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not ProductDto p)
                return;

            if (e.ColumnIndex == 1)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == 3)
                e.CellStyle.ForeColor = p.IsActive ? FloraTheme.Success : FloraTheme.TextMuted;
            else if (!p.IsActive)
                e.CellStyle.ForeColor = FloraTheme.TextMuted;
        }

        private ProductDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as ProductDto : null;

        private void UpdateButtons()
        {
            var p = Selected();
            btnEdit.Enabled = btnToggle.Enabled = p != null;
            btnToggle.Text = p is { IsActive: false } ? "Activate" : "Deactivate";
        }

        private async Task EditAsync(ProductDto? product)
        {
            using var dialog = new ProductEditForm(_service, product);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private async Task ToggleAsync()
        {
            if (Selected() is not ProductDto p)
                return;

            var result = await _service.SetActiveAsync(p.ProductId, !p.IsActive);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Product status", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }
    }
}
