using System;
using System.Drawing;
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
    /// Super Admin reports across all shops: pick a report (and the dates, for the reports that use them),
    /// look at the summary and table, then Print or Export PDF (ReportPrinter, the same pages as the shops'
    /// Reports screen). Each export is written to the audit log. Totals per shop only - never customers.
    /// </summary>
    public class PlatformReportsForm : Form
    {
        private sealed class ReportOption
        {
            public string Key { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;

            /// <summary>False for "as of today" reports: the dates are greyed out.</summary>
            public bool UsesPeriod { get; init; }

            public override string ToString() => Name;
        }

        // Keys and titles as in AdminController.Reports.cs.
        private static readonly ReportOption[] Options =
        {
            new() { Key = "shops-and-plans", Name = "Shops and Plans" },
            new() { Key = "subscription-revenue", Name = "Subscription Revenue by Month", UsesPeriod = true },
            new() { Key = "expiring-subscriptions", Name = "Expiring and Expired Subscriptions" },
            new() { Key = "sales-per-shop", Name = "Sales Summary per Shop", UsesPeriod = true }
        };

        private readonly AdminService _service;
        private readonly SessionContext _session;

        // The report on screen, and what it was generated with (the export is named and logged with these).
        private ReportResultDto? _result;
        private ReportOption? _resultOption;
        private DateTime _resultFrom;
        private DateTime _resultTo;

        private readonly ComboBox cmbType = new();
        private readonly DateTimePicker dtpFrom = new();
        private readonly DateTimePicker dtpTo = new();
        private readonly RoundedButton btnGenerate = PageKit.Button("Generate Report", 160, primary: true);
        private readonly RoundedButton btnExport = PageKit.Button("Export PDF", 130);
        private readonly RoundedButton btnPrint = PageKit.Button("Print", 100);

        private readonly StatCard[] _tiles =
        {
            PageKit.Tile(IconKind.Store, FloraTheme.SoftPurple, FloraTheme.Primary, "Shops"),
            PageKit.Tile(IconKind.CheckCircle, Color.FromArgb(220, 252, 231), Color.FromArgb(22, 120, 60), "Active Shops"),
            PageKit.Tile(IconKind.Receipt, Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235), "Branches"),
            PageKit.Tile(IconKind.Card, Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9), "Monthly Subscription Revenue")
        };

        private readonly DataGridView grid = new();
        private readonly Label lblNote = new();

        public PlatformReportsForm(ApiClient api, SessionContext session)
        {
            _service = new AdminService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await GenerateAsync();
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Platform Reports");

            // ---- table + note ----

            FloraTheme.StyleGrid(grid);
            grid.AutoGenerateColumns = false;
            grid.Dock = DockStyle.Fill;
            PageKit.EmptyMessage(grid, "Nothing to show for this report.");

            lblNote.Dock = DockStyle.Bottom;
            lblNote.Height = 38;
            lblNote.Padding = new Padding(14, 8, 14, 0);
            lblNote.ForeColor = FloraTheme.TextMuted;
            lblNote.Font = FloraTheme.Regular(8.5F);
            lblNote.UseMnemonic = false;

            var data = new Panel { BackColor = Color.White };
            data.Controls.Add(grid);      // Fill first (docked last)
            data.Controls.Add(lblNote);

            // Docking: first added = docked last (Fill); the header is added last so it sits on top.
            Controls.Add(PageKit.Card("REPORT DATA", data));
            Controls.Add(PageKit.TileRow(_tiles));
            Controls.Add(BuildConfig());
            Controls.Add(PageKit.Header("Platform Reports", "Reports across every shop, to print or save as PDF"));

            ResumeLayout(false);
            PerformLayout();
        }

        private Panel BuildConfig()
        {
            var card = new CardPanel { Dock = DockStyle.Fill };

            card.Controls.Add(Caption("Report", 20));
            cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbType.FlatStyle = FlatStyle.Flat;
            cmbType.BackColor = Color.White;
            cmbType.Font = FloraTheme.Regular(10F);
            cmbType.Location = new Point(20, 34);
            cmbType.Width = 300;
            cmbType.Items.AddRange(Options);
            cmbType.SelectedIndex = 0;
            card.Controls.Add(cmbType);

            card.Controls.Add(Caption("From", 340));
            ConfigureDate(dtpFrom, DateTime.Today.AddMonths(-12), 340);
            card.Controls.Add(dtpFrom);

            card.Controls.Add(Caption("To", 520));
            ConfigureDate(dtpTo, DateTime.Today, 520);
            card.Controls.Add(dtpTo);

            btnGenerate.Size = new Size(160, 38);
            btnGenerate.Location = new Point(20, 72);
            btnExport.Size = new Size(130, 38);
            btnExport.Location = new Point(192, 72);
            btnPrint.Size = new Size(100, 38);
            btnPrint.Location = new Point(334, 72);

            card.Controls.Add(btnGenerate);
            card.Controls.Add(btnExport);
            card.Controls.Add(btnPrint);

            // Set after the first selection above, so choosing a report regenerates it.
            cmbType.SelectedIndexChanged += async (_, _) => await GenerateAsync();
            btnGenerate.Click += async (_, _) => await GenerateAsync();
            btnExport.Click += async (_, _) => await ExportPdfAsync();
            btnPrint.Click += (_, _) => CreatePrinter("Print")?.Preview(this);

            ShowPeriodUse();

            var host = new Panel
            {
                Dock = DockStyle.Top,
                Height = 134,
                Padding = new Padding(0, 0, 0, 10),
                BackColor = Color.Transparent
            };
            host.Controls.Add(card);
            return host;
        }

        private static Label Caption(string text, int x) => new()
        {
            Text = text,
            Font = FloraTheme.Bold(8.5F),
            ForeColor = FloraTheme.TextDark,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, 14)
        };

        private static void ConfigureDate(DateTimePicker dtp, DateTime value, int x)
        {
            dtp.Format = DateTimePickerFormat.Short;
            dtp.Font = FloraTheme.Regular(10F);
            dtp.Value = value;
            dtp.Location = new Point(x, 34);
            dtp.Width = 160;
        }

        /// <summary>The dates only matter for the reports over a period.</summary>
        private void ShowPeriodUse()
        {
            bool uses = (cmbType.SelectedItem as ReportOption)?.UsesPeriod == true;
            dtpFrom.Enabled = uses;
            dtpTo.Enabled = uses;
        }

        // =========================================================
        // GENERATE
        // =========================================================

        private void SetBusy(bool busy)
        {
            btnGenerate.Enabled = !busy;
            btnExport.Enabled = !busy;
            btnPrint.Enabled = !busy;
            btnGenerate.Text = busy ? "Generating..." : "Generate Report";
            UseWaitCursor = busy;
        }

        private async Task GenerateAsync()
        {
            if (this.IsGone() || cmbType.SelectedItem is not ReportOption option)
                return;

            ShowPeriodUse();

            DateTime from = dtpFrom.Value.Date, to = dtpTo.Value.Date;

            if (option.UsesPeriod && to < from)
            {
                MessageBox.Show(this, "The end date must be on or after the start date.", "Platform Reports",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetBusy(true);

            try
            {
                var response = await _service.GetPlatformReportAsync(option.Key, from, to);

                if (this.IsGone())
                    return;

                if (!response.Success || response.Data == null)
                {
                    MessageBox.Show(this, response.Message, "Unable to generate report",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _result = response.Data;
                _resultOption = option;
                _resultFrom = from;
                _resultTo = to;

                for (int i = 0; i < _tiles.Length && i < _result.Stats.Count; i++)
                    _tiles[i].SetValues(_result.Stats[i].Value, _result.Stats[i].Label);

                ReportPrinter.FillGrid(grid, _result);
                lblNote.Text = _result.Note;
            }
            finally
            {
                if (!this.IsGone())
                    SetBusy(false);
            }
        }

        // =========================================================
        // EXPORT PDF + PRINT
        // =========================================================

        private ReportPrinter? CreatePrinter(string caption)
        {
            if (_result == null)
            {
                MessageBox.Show(this, "Generate a report first.", caption,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }

            return new ReportPrinter(_result, "Florafern CRM · Platform", $"{_session.FullName} (Super Admin)");
        }

        private async Task ExportPdfAsync()
        {
            if (CreatePrinter("Export PDF") is not ReportPrinter printer || _resultOption is not ReportOption option)
                return;

            string suffix = option.UsesPeriod
                ? $"{_resultFrom:yyyyMMdd}_{_resultTo:yyyyMMdd}"
                : DateTime.Today.ToString("yyyyMMdd");

            if (!printer.ExportPdf(this, ReportPrinter.FileName(_result!.Title, suffix)))
                return;

            // For the audit log ("Exported Platform report ..."). The file is already saved, so a failure
            // here is not reported to the user.
            await _service.LogPlatformReportExportedAsync(option.Key, _resultFrom, _resultTo);
        }
    }
}
