using System;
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
    /// Super Admin home: how many shops subscribe, the monthly subscription revenue, sales across all
    /// shops, shops per plan, and subscriptions that end within 30 days.
    /// </summary>
    public class PlatformDashboardForm : Form
    {
        private readonly AdminService _service;

        private readonly StatCard tileShops = PageKit.Tile(IconKind.Store, FloraTheme.SoftPurple, FloraTheme.Primary, "Subscribed Shops");
        private readonly StatCard tileActive = PageKit.Tile(IconKind.CheckCircle, FloraTheme.SuccessSoft, FloraTheme.Success, "Active Shops");
        private readonly StatCard tileRevenue = PageKit.Tile(IconKind.Card, Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9), "Monthly Subscription Revenue");
        private readonly StatCard tileSales = PageKit.Tile(IconKind.Trend, Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235), "Sales Across Shops (12 months)");

        private readonly BarChart chartTiers = new() { IsMoney = false };
        private readonly DataGridView gridExpiring = PageKit.Grid(("SHOP", 40), ("PLAN", 20), ("ENDS", 20), ("FEE / MONTH", 20));

        /// <summary>Asks MainForm to open another Super Admin module (e.g. "Subscriptions").</summary>
        public event Action<string>? NavigateToModule;

        public PlatformDashboardForm(ApiClient api)
        {
            _service = new AdminService(api);

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Platform Dashboard");

            var btnSubs = PageKit.Button("Manage Subscriptions", 190);
            btnSubs.Click += (_, _) => NavigateToModule?.Invoke("Subscriptions");

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var tierCard = PageKit.Card("ACTIVE SHOPS BY PLAN", chartTiers);
            tierCard.Margin = new Padding(0, 0, 5, 10);
            var expiringCard = PageKit.Card("SUBSCRIPTIONS ENDING WITHIN 30 DAYS", gridExpiring, btnSubs);
            PageKit.EmptyMessage(gridExpiring, "No subscriptions end in the next 30 days.");
            expiringCard.Margin = new Padding(5, 0, 0, 10);

            body.Controls.Add(tierCard, 0, 0);
            body.Controls.Add(expiringCard, 1, 0);

            // Docking: first added = docked last (Fill).
            Controls.Add(body);
            Controls.Add(PageKit.TileRow(tileShops, tileActive, tileRevenue, tileSales));
            Controls.Add(PageKit.Header("Platform Dashboard", "All subscribed flower shops at a glance"));

            ResumeLayout(false);
            PerformLayout();
        }

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetPlatformBiAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load the platform dashboard",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var d = result.Data;

                tileShops.SetValues(d.TotalTenants.ToString("N0"), "Subscribed Shops");
                tileActive.SetValues(d.ActiveTenants.ToString("N0"), "Active Shops",
                    d.TotalTenants > d.ActiveTenants ? $"{d.TotalTenants - d.ActiveTenants} deactivated" : string.Empty);
                tileRevenue.SetValues(FloraTheme.Money(d.MonthlyRecurringRevenue), "Monthly Subscription Revenue");
                tileSales.SetValues(FloraTheme.Money(d.TotalSalesAllTenants), "Sales Across Shops (12 months)");

                chartTiers.SetData(d.TenantsPerTier.Select(t => (t.Tier.ToString(), (decimal)t.Count)), isMoney: false);

                gridExpiring.Rows.Clear();
                foreach (var s in d.ExpiringSoon)
                {
                    gridExpiring.Rows.Add(
                        s.TenantName,
                        s.Tier.ToString(),
                        s.EndDate?.ToLocalTime().ToString("MMM d, yyyy") ?? FloraTheme.Dash,
                        FloraTheme.Money(s.MonthlyFee));
                }

                gridExpiring.ClearSelection();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }
    }
}
