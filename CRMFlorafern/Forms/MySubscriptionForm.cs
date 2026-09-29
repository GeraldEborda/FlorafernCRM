using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Owner: the shop's current plan, what it includes, and its subscription history. Read-only -
    /// plan changes go through Florafern (the Super Admin).
    /// </summary>
    public class MySubscriptionForm : Form
    {
        private readonly AdminService _service;

        private readonly StatCard tilePlan = PageKit.Tile(IconKind.Card, FloraTheme.SoftPurple, FloraTheme.Primary, "Current Plan");
        private readonly StatCard tileFee = PageKit.Tile(IconKind.Receipt, Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9), "Monthly Fee");
        private readonly StatCard tileEnds = PageKit.Tile(IconKind.Calendar, Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235), "Plan Ends");

        private readonly DataGridView gridFeatures = PageKit.Grid(("FEATURE", 35), ("INCLUDED", 15), ("AVAILABLE FROM", 50));
        private readonly DataGridView gridHistory = PageKit.Grid(("PLAN", 16), ("STARTED", 20), ("ENDED", 20), ("FEE / MONTH", 18), ("STATUS", 26));

        public MySubscriptionForm(ApiClient api)
        {
            _service = new AdminService(api);

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Subscription");

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var featuresCard = PageKit.Card("WHAT YOUR PLAN INCLUDES", gridFeatures);
            featuresCard.Margin = new Padding(0, 0, 5, 10);
            var historyCard = PageKit.Card("SUBSCRIPTION HISTORY", gridHistory);
            historyCard.Margin = new Padding(5, 0, 0, 10);

            body.Controls.Add(featuresCard, 0, 0);
            body.Controls.Add(historyCard, 1, 0);

            gridFeatures.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 1 && e.CellStyle != null)
                    e.CellStyle.ForeColor = Equals(e.Value, "Yes") ? FloraTheme.Success : FloraTheme.TextMuted;
            };

            Controls.Add(body);
            Controls.Add(PageKit.TileRow(tilePlan, tileFee, tileEnds));
            Controls.Add(PageKit.Header("Subscription", "Your shop's Florafern plan. To change it, please contact Florafern."));

            ResumeLayout(false);
            PerformLayout();
        }

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetMySubscriptionAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load your subscription",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var d = result.Data;

                tilePlan.SetValues(d.Tier.ToString(), "Current Plan");
                tileFee.SetValues(d.Current != null ? FloraTheme.Money(d.Current.MonthlyFee) : FloraTheme.Dash, "Monthly Fee");
                tileEnds.SetValues(
                    d.Current?.EndDate?.ToLocalTime().ToString("MMM d, yyyy") ?? (d.Current != null ? "No end date" : FloraTheme.Dash),
                    "Plan Ends");

                gridFeatures.Rows.Clear();
                foreach (var feature in Enum.GetValues<Feature>())
                {
                    bool included = d.Features.Contains(feature.ToString());
                    gridFeatures.Rows.Add(
                        FeatureLabel(feature),
                        included ? "Yes" : "No",
                        $"{TierFeatures.MinimumTierFor(feature)} plan");
                }
                gridFeatures.ClearSelection();

                gridHistory.Rows.Clear();
                foreach (var s in d.History)
                {
                    gridHistory.Rows.Add(
                        s.Tier.ToString(),
                        s.StartDate.ToLocalTime().ToString("MMM d, yyyy"),
                        s.EndDate?.ToLocalTime().ToString("MMM d, yyyy") ?? FloraTheme.Dash,
                        FloraTheme.Money(s.MonthlyFee),
                        s.Status);
                }
                gridHistory.ClearSelection();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        /// <summary>Plain-English name of a plan feature (also used by the Super Admin's Change Plan dialog).</summary>
        internal static string FeatureLabel(Feature feature) => feature switch
        {
            Feature.MainTransaction => "Sales & Credit",
            Feature.DataCollection => "Customers, Occasions & Feedback",
            Feature.BusinessIntelligence => "Business Intelligence & Reports",
            Feature.Actions => "Reminders, Loyalty & Campaigns",
            Feature.Branching => "Multiple Branches",
            _ => feature.ToString()
        };
    }
}
