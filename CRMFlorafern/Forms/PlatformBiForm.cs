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
    /// Super Admin Business Intelligence across all shops: monthly sales over 12 months, the top shops,
    /// and totals per shop. Only totals per shop are shown - never individual customers.
    /// </summary>
    public class PlatformBiForm : Form
    {
        private readonly AdminService _service;

        private readonly LineChart chartMonthly = new() { IsMoney = true };
        private readonly BarChart chartTop = new() { IsMoney = true };
        private readonly DataGridView gridShops = PageKit.Grid(("SHOP", 34), ("PLAN", 16), ("SALES (12 MONTHS)", 26), ("TRANSACTIONS", 24));

        public PlatformBiForm(ApiClient api)
        {
            _service = new AdminService(api);

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Platform BI");

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

            var monthlyCard = PageKit.Card("SALES ACROSS ALL SHOPS, LAST 12 MONTHS", chartMonthly);
            body.Controls.Add(monthlyCard, 0, 0);
            body.SetColumnSpan(monthlyCard, 2);

            var topCard = PageKit.Card("TOP SHOPS BY SALES", chartTop);
            topCard.Margin = new Padding(0, 0, 5, 10);
            var shopsCard = PageKit.Card("TOTALS PER SHOP", gridShops);
            shopsCard.Margin = new Padding(5, 0, 0, 10);

            body.Controls.Add(topCard, 0, 1);
            body.Controls.Add(shopsCard, 1, 1);

            Controls.Add(body);
            Controls.Add(PageKit.Header("Platform BI", "Sales and growth across every subscribed shop"));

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
                    MessageBox.Show(this, result.Message, "Unable to load Platform BI",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var d = result.Data;

                chartMonthly.SetData(d.Monthly.Select(m => (m.Month.ToString("MMM"), m.Sales)));
                chartTop.SetData(d.TopTenants.Take(6).Select(t => (t.TenantName, t.TotalSales)), isMoney: true);

                gridShops.Rows.Clear();
                foreach (var t in d.TopTenants)
                {
                    gridShops.Rows.Add(
                        t.TenantName,
                        t.Tier.ToString(),
                        FloraTheme.Money(t.TotalSales),
                        t.TransactionCount.ToString("N0"));
                }
                gridShops.ClearSelection();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }
    }
}
