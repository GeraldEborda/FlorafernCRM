using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Super Admin: every subscribed shop, with its plan, size and sales. Add a shop (with its Owner
    /// account), edit its details, change its plan, or (de)activate it.
    /// </summary>
    public class ShopsForm : Form
    {
        private readonly AdminService _service;

        private readonly DataGridView grid = PageKit.Grid(
            ("SHOP", 20), ("CODE", 11), ("PLAN", 11), ("STATUS", 9), ("BRANCHES", 9),
            ("STAFF", 7), ("CUSTOMERS", 10), ("TOTAL SALES", 13), ("PLAN ENDS", 10));

        private readonly RoundedButton btnEdit = PageKit.Button("Edit", 90);
        private readonly RoundedButton btnPlan = PageKit.Button("Change Plan", 130);
        private readonly RoundedButton btnToggle = PageKit.Button("Deactivate", 120);
        private readonly RoundedButton btnOwnerPassword = PageKit.Button("Reset Owner Password", 190);

        public ShopsForm(ApiClient api)
        {
            _service = new AdminService(api);

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Shops");

            var btnNew = PageKit.Button("New Shop", 140, primary: true, icon: IconKind.Plus);
            btnNew.Click += async (_, _) => await EditAsync(null);

            btnEdit.Click += async (_, _) => { if (Selected() is TenantListItemDto t) await EditAsync(t); };
            btnPlan.Click += async (_, _) => await ChangePlanAsync();
            btnToggle.Click += async (_, _) => await ToggleAsync();
            btnOwnerPassword.Click += (_, _) => ResetOwnerPassword();

            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += (_, _) => UpdateButtons();
            grid.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0 && Selected() is TenantListItemDto t) await EditAsync(t); };

            Controls.Add(PageKit.Card("SUBSCRIBED SHOPS", grid, btnEdit, btnPlan, btnToggle, btnOwnerPassword));
            Controls.Add(PageKit.Header("Shops", "Every flower shop subscribed to Florafern CRM", btnNew));

            ResumeLayout(false);
            PerformLayout();
        }

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetShopsAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load shops",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                Fill(result.Data);
            }
            finally
            {
                if (!this.IsGone())
                {
                    Cursor = Cursors.Default;
                    UpdateButtons();
                }
            }
        }

        private void Fill(List<TenantListItemDto> shops)
        {
            int? keep = Selected()?.TenantId;

            grid.Rows.Clear();

            foreach (var t in shops)
            {
                int i = grid.Rows.Add(
                    t.Name,
                    t.Slug,
                    t.Tier.ToString(),
                    t.IsActive ? "Active" : "Inactive",
                    t.BranchCount,
                    t.UserCount,
                    t.CustomerCount.ToString("N0"),
                    FloraTheme.Money(t.TotalSales),
                    t.SubscriptionEndDate?.ToLocalTime().ToString("MMM d, yyyy") ?? "No active plan");

                grid.Rows[i].Tag = t;
                grid.Rows[i].Selected = t.TenantId == keep;
            }

            if (keep == null)
                grid.ClearSelection();
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not TenantListItemDto t)
                return;

            if (e.ColumnIndex == 0)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == 3)
                e.CellStyle.ForeColor = t.IsActive ? FloraTheme.Success : FloraTheme.TextMuted;

            if (e.ColumnIndex == 8 && t.SubscriptionEndDate == null)
                e.CellStyle.ForeColor = FloraTheme.Danger;
        }

        private TenantListItemDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as TenantListItemDto : null;

        private void UpdateButtons()
        {
            var t = Selected();
            btnEdit.Enabled = btnPlan.Enabled = btnToggle.Enabled = btnOwnerPassword.Enabled = t != null;
            btnToggle.Text = t is { IsActive: false } ? "Activate" : "Deactivate";
        }

        private async Task EditAsync(TenantListItemDto? shop)
        {
            using var dialog = new ShopEditForm(_service, shop);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        /// <summary>For an Owner who forgot their password: set a new one (asked twice) for them to change at sign-in.</summary>
        private void ResetOwnerPassword()
        {
            if (Selected() is not TenantListItemDto t)
                return;

            OwnerPasswordResetDto? owner = null;

            using var dialog = new ResetPasswordForm($"Owner of {t.Name}", async password =>
            {
                var result = await _service.ResetOwnerPasswordAsync(t.TenantId, password);
                owner = result.Data;
                return result;
            });

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            string who = owner != null ? $"{owner.OwnerName} ({owner.Username})" : $"The Owner of {t.Name}";

            MessageBox.Show(this,
                $"{who} can now sign in with the new password. Give it to them securely; " +
                "they will be asked to choose their own password when they sign in. Any open sessions were signed out.",
                "Owner password reset", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private async Task ChangePlanAsync()
        {
            if (Selected() is not TenantListItemDto t)
                return;

            using var dialog = new ChangePlanForm(_service, t.TenantId, t.Name, t.Tier);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private async Task ToggleAsync()
        {
            if (Selected() is not TenantListItemDto t)
                return;

            bool activate = !t.IsActive;

            if (!activate)
            {
                var confirm = MessageBox.Show(this,
                    $"Deactivate {t.Name}?\n\nIts staff will not be able to sign in. Its data is kept, and you can activate it again later.",
                    "Deactivate shop", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            var result = await _service.SetShopActiveAsync(t.TenantId, activate);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Shop status", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }
    }
}
