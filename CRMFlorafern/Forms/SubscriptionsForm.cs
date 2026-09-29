using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Super Admin: every subscription of every shop (current and past). Change a shop's plan or cancel
    /// an active subscription; a shop with no active subscription cannot sign in.
    /// </summary>
    public class SubscriptionsForm : Form
    {
        private static readonly string[] Filters = { "All", "Active", "Expired", "Cancelled" };

        private readonly AdminService _service;
        private List<SubscriptionDto> _all = new();

        private readonly ChipPicker chipFilter = new(Filters, 500);
        private readonly DataGridView grid = PageKit.Grid(
            ("SHOP", 20), ("PLAN", 12), ("STARTED", 12), ("ENDS", 12), ("FEE / MONTH", 11), ("STATUS", 10), ("NOTES", 23));

        private readonly RoundedButton btnPlan = PageKit.Button("Change Plan", 130);
        private readonly RoundedButton btnCancelSub = PageKit.Button("Cancel Subscription", 170);

        public SubscriptionsForm(ApiClient api)
        {
            _service = new AdminService(api);

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Subscriptions");

            chipFilter.SingleSelect = true;
            chipFilter.BackColor = FloraTheme.SoftBackground;
            chipFilter.SelectValue("All");
            chipFilter.Location = new Point(0, 4);
            chipFilter.SelectionChanged += (_, _) => ApplyFilter();

            var chips = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.Transparent };
            chips.Controls.Add(chipFilter);

            btnPlan.Click += async (_, _) => await ChangePlanAsync();
            btnCancelSub.Click += async (_, _) => await CancelAsync();
            FloraTheme.StyleDanger(btnCancelSub);

            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += (_, _) => UpdateButtons();

            Controls.Add(PageKit.Card("SUBSCRIPTIONS", grid, btnPlan, btnCancelSub));
            Controls.Add(chips);
            Controls.Add(PageKit.Header("Subscriptions", "Plans, renewals and cancellations for every shop"));

            ResumeLayout(false);
            PerformLayout();
        }

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetSubscriptionsAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load subscriptions",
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
            string filter = chipFilter.SelectedValue;
            var list = filter == "All" ? _all : _all.Where(s => s.Status == filter).ToList();

            grid.Rows.Clear();

            foreach (var s in list)
            {
                int i = grid.Rows.Add(
                    s.TenantName,
                    s.Tier.ToString(),
                    s.StartDate.ToLocalTime().ToString("MMM d, yyyy"),
                    s.EndDate?.ToLocalTime().ToString("MMM d, yyyy") ?? "No end date",
                    FloraTheme.Money(s.MonthlyFee),
                    s.Status,
                    s.Notes ?? string.Empty);

                grid.Rows[i].Tag = s;
            }

            grid.ClearSelection();
            UpdateButtons();
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not SubscriptionDto s)
                return;

            if (e.ColumnIndex == 0)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == 5)
                e.CellStyle.ForeColor = s.Status switch
                {
                    "Active" => FloraTheme.Success,
                    "Cancelled" => FloraTheme.Danger,
                    _ => FloraTheme.TextMuted
                };

            if (e.ColumnIndex == 6)
                e.CellStyle.ForeColor = FloraTheme.TextMuted;
        }

        private SubscriptionDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as SubscriptionDto : null;

        private void UpdateButtons()
        {
            var s = Selected();
            btnPlan.Enabled = s != null;
            btnCancelSub.Enabled = s is { Status: "Active" };
        }

        private async Task ChangePlanAsync()
        {
            if (Selected() is not SubscriptionDto s)
                return;

            // The shop's current plan: its Active subscription, otherwise the selected row's.
            var current = _all.FirstOrDefault(x => x.TenantId == s.TenantId && x.Status == "Active") ?? s;

            using var dialog = new ChangePlanForm(_service, s.TenantId, s.TenantName, current.Tier);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private async Task CancelAsync()
        {
            if (Selected() is not SubscriptionDto { Status: "Active" } s)
                return;

            var confirm = MessageBox.Show(this,
                $"Cancel {s.TenantName}'s {s.Tier} subscription now?\n\n" +
                "Its staff will not be able to sign in until the shop gets a new plan (Change Plan).",
                "Cancel subscription", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
                return;

            var result = await _service.CancelSubscriptionAsync(s.SubscriptionId);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Cancel subscription", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }
    }
}
