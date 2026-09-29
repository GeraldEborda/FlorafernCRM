using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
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
    /// Reports (Owner / Manager): pick a category and report type, choose the dates, Generate,
    /// then look at the summary tiles, chart and table, Export CSV or Print.
    /// Create it with:  new ReportsForm(apiClient, sessionContext)
    /// </summary>
    public class ReportsForm : Form
    {
        private const int Gap = 16;

        private sealed class ReportOption
        {
            public string Key { get; init; } = string.Empty;
            public string Name { get; init; } = string.Empty;
            public override string ToString() => Name;
        }

        private static ReportOption Opt(string key, string name) => new() { Key = key, Name = name };

        private static readonly (string Name, IconKind Icon, ReportOption[] Options)[] Categories =
        {
            ("Customer Reports", IconKind.Users,
                new[] { Opt("customer-growth", "Customer Growth"), Opt("top-customers", "Top Customers") }),

            ("Sales Reports", IconKind.Receipt,
                new[] { Opt("daily-sales", "Daily Sales"), Opt("sales-by-product", "Sales by Product"), Opt("payment-methods", "Payment Methods") }),

            ("Loyalty Reports", IconKind.Star,
                new[] { Opt("points-earned", "Points Earned & Redeemed") }),

            ("Credit Reports", IconKind.Card,
                new[] { Opt("outstanding-balances", "Outstanding Balances") }),

            ("Marketing Reports", IconKind.Megaphone,
                new[] { Opt("reminder-activity", "Reminder Activity") })
        };

        private readonly ReportService _service;
        private readonly SessionContext _session;

        private ReportResultDto? _result;
        private int _category = -1;

        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly List<RoundedButton> _categoryButtons = new();
        private readonly Panel pnlRight = new();

        private readonly CardPanel cardConfig = new();
        private readonly ComboBox cmbType = new();
        private readonly DateTimePicker dtpFrom = new();
        private readonly DateTimePicker dtpTo = new();
        private readonly RoundedButton btnGenerate = new();
        private readonly RoundedButton btnExport = new();
        private readonly RoundedButton btnPrint = new();

        private readonly CardPanel[] _tiles = new CardPanel[4];
        private readonly Label[] _tileValues = new Label[4];
        private readonly Label[] _tileCaptions = new Label[4];

        private readonly CardPanel cardChart = new();
        private readonly Label lblChartTitle = new();
        private readonly LineChart lineChart = new();
        private readonly BarChart barChart = new();

        private readonly CardPanel cardData = new();
        private readonly Label lblDataTitle = new();
        private readonly DataGridView grid = new();
        private readonly Label lblNote = new();

        public ReportsForm(ApiClient api, SessionContext session)
        {
            _service = new ReportService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await SetCategoryAsync(0);
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Reports";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1180, 720);
            MinimumSize = new Size(980, 560);
            StartPosition = FormStartPosition.CenterScreen;

            // ---------------- header ----------------

            lblTitle.Text = "Reports";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblSubtitle.Text = "Generate and export business reports";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;
            lblSubtitle.Location = new Point(2, 46);

            var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Color.Transparent };
            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSubtitle);

            // ---------------- left: categories ----------------

            var pnlLeft = new Panel
            {
                Dock = DockStyle.Left,
                Width = 236,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 16, 0)
            };

            for (int i = 0; i < Categories.Length; i++)
            {
                int index = i;

                var button = new RoundedButton
                {
                    Text = Categories[i].Name,
                    Icon = Categories[i].Icon,
                    Size = new Size(212, 46),
                    Location = new Point(0, i * 54)
                };

                button.Click += async (_, _) => await SetCategoryAsync(index);

                _categoryButtons.Add(button);
                pnlLeft.Controls.Add(button);
            }

            // ---------------- right: configuration + result ----------------

            pnlRight.Dock = DockStyle.Fill;
            pnlRight.AutoScroll = true;
            pnlRight.BackColor = FloraTheme.SoftBackground;
            pnlRight.Resize += (_, _) => LayoutRight();

            BuildConfigCard();
            BuildTiles();
            BuildChartCard();
            BuildDataCard();

            pnlRight.Controls.Add(cardConfig);
            foreach (var tile in _tiles) pnlRight.Controls.Add(tile);
            pnlRight.Controls.Add(cardChart);
            pnlRight.Controls.Add(cardData);

            // Docking: first added = docked last (Fill).
            Controls.Add(pnlRight);
            Controls.Add(pnlLeft);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();

            LayoutRight();
        }

        private static Label Caption(string text, int x, int y) => new()
        {
            Text = text,
            Font = FloraTheme.Bold(8.5F),
            ForeColor = FloraTheme.TextDark,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y)
        };

        private static Label CardTitle(string text, int x, int y) => new()
        {
            Text = text,
            Font = FloraTheme.Heading(12F),
            ForeColor = FloraTheme.TextDark,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y)
        };

        private void BuildConfigCard()
        {
            cardConfig.Controls.Add(CardTitle("Report Configuration", 20, 14));

            cardConfig.Controls.Add(Caption("Report Type", 20, 54));
            cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbType.FlatStyle = FlatStyle.Flat;
            cmbType.BackColor = Color.White;
            cmbType.Font = FloraTheme.Regular(10F);
            cmbType.Location = new Point(20, 74);
            cmbType.Width = 300;
            cardConfig.Controls.Add(cmbType);

            cardConfig.Controls.Add(Caption("From", 340, 54));
            ConfigureDate(dtpFrom, DateTime.Today.AddMonths(-12), 340);

            cardConfig.Controls.Add(Caption("To", 520, 54));
            ConfigureDate(dtpTo, DateTime.Today, 520);

            btnGenerate.Text = "Generate Report";
            btnGenerate.Size = new Size(160, 38);
            btnGenerate.Location = new Point(20, 106);
            FloraTheme.StylePrimary(btnGenerate);
            btnGenerate.Click += async (_, _) => await GenerateAsync();

            btnExport.Text = "Export CSV";
            btnExport.Size = new Size(130, 38);
            btnExport.Location = new Point(192, 106);
            FloraTheme.StyleSecondary(btnExport);
            btnExport.Click += (_, _) => ExportCsv();

            btnPrint.Text = "Print";
            btnPrint.Size = new Size(100, 38);
            btnPrint.Location = new Point(334, 106);
            FloraTheme.StyleSecondary(btnPrint);
            btnPrint.Click += (_, _) => PrintReport();

            cardConfig.Controls.Add(btnGenerate);
            cardConfig.Controls.Add(btnExport);
            cardConfig.Controls.Add(btnPrint);
        }

        private void ConfigureDate(DateTimePicker dtp, DateTime value, int x)
        {
            dtp.Format = DateTimePickerFormat.Short;
            dtp.Font = FloraTheme.Regular(10F);
            dtp.Value = value;
            dtp.Location = new Point(x, 74);
            dtp.Width = 160;
            cardConfig.Controls.Add(dtp);
        }

        private void BuildTiles()
        {
            var captions = new[] { "Total Sales", "Total Customers", "Loyalty Points", "Outstanding" };
            var colors = new[] { FloraTheme.Success, FloraTheme.PrimaryDark, FloraTheme.Primary, FloraTheme.Warning };

            for (int i = 0; i < 4; i++)
            {
                var tile = new CardPanel { Radius = 10, Padding = new Padding(0, 10, 0, 0) };

                var value = new Label
                {
                    Text = FloraTheme.Dash,
                    Font = FloraTheme.Heading(16F),
                    ForeColor = colors[i],
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Top,
                    Height = 42,
                    UseMnemonic = false
                };

                var caption = new Label
                {
                    Text = captions[i],
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = false,
                    TextAlign = ContentAlignment.TopCenter,
                    Dock = DockStyle.Fill,
                    UseMnemonic = false
                };

                // Fill added first (docked last), Top second.
                tile.Controls.Add(caption);
                tile.Controls.Add(value);

                _tiles[i] = tile;
                _tileValues[i] = value;
                _tileCaptions[i] = caption;
            }
        }

        private void BuildChartCard()
        {
            lblChartTitle.Text = "Chart";
            lblChartTitle.Font = FloraTheme.Heading(12F);
            lblChartTitle.ForeColor = FloraTheme.TextDark;
            lblChartTitle.AutoSize = true;
            lblChartTitle.UseMnemonic = false;
            lblChartTitle.Location = new Point(20, 14);

            cardChart.Controls.Add(lblChartTitle);
            cardChart.Controls.Add(lineChart);
            cardChart.Controls.Add(barChart);

            lineChart.Visible = false;
        }

        private void BuildDataCard()
        {
            lblDataTitle.Text = "Detailed Data";
            lblDataTitle.Font = FloraTheme.Heading(12F);
            lblDataTitle.ForeColor = FloraTheme.TextDark;
            lblDataTitle.AutoSize = true;
            lblDataTitle.UseMnemonic = false;
            lblDataTitle.Location = new Point(20, 14);

            FloraTheme.StyleGrid(grid);
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 36;
            grid.ColumnHeadersHeight = 34;
            grid.CellFormatting += Grid_CellFormatting;

            lblNote.ForeColor = FloraTheme.TextMuted;
            lblNote.Font = FloraTheme.Regular(8.5F);
            lblNote.AutoSize = false;
            lblNote.UseMnemonic = false;

            cardData.Controls.Add(lblDataTitle);
            cardData.Controls.Add(grid);
            cardData.Controls.Add(lblNote);
        }

        // =========================================================
        // LAYOUT
        // =========================================================

        private void LayoutRight()
        {
            if (_tiles[3] == null)
                return;

            int w = Math.Max(640, PageKit.UsableWidth(pnlRight) - 2);
            int y = 0;

            cardConfig.SetBounds(0, y, w, 156);
            y += 156 + Gap;

            int tileW = (w - 3 * Gap) / 4;

            for (int i = 0; i < 4; i++)
                _tiles[i].SetBounds(i * (tileW + Gap), y, tileW, 84);

            y += 84 + Gap;

            const int chartHeight = 320;
            cardChart.SetBounds(0, y, w, chartHeight);
            lineChart.SetBounds(16, 50, w - 32, chartHeight - 50 - 12);
            barChart.SetBounds(16, 50, w - 32, chartHeight - 50 - 12);
            y += chartHeight + Gap;

            const int dataHeight = 480;
            cardData.SetBounds(0, y, w, dataHeight);
            grid.SetBounds(1, 46, w - 2, dataHeight - 46 - 40);
            lblNote.SetBounds(20, dataHeight - 34, w - 40, 26);
        }

        // =========================================================
        // CATEGORY + GENERATE
        // =========================================================

        private async Task SetCategoryAsync(int index)
        {
            if (index == _category)
                return;

            _category = index;

            for (int i = 0; i < _categoryButtons.Count; i++)
            {
                if (i == index)
                    FloraTheme.StylePrimary(_categoryButtons[i]);
                else
                    FloraTheme.StyleSecondary(_categoryButtons[i]);
            }

            cmbType.Items.Clear();

            foreach (var option in Categories[index].Options)
                cmbType.Items.Add(option);

            cmbType.SelectedIndex = 0;

            await GenerateAsync();
        }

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

            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show(this, "The end date must be on or after the start date.", "Reports",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetBusy(true);

            try
            {
                var response = await _service.GetAsync(option.Key, dtpFrom.Value.Date, dtpTo.Value.Date, _session.ViewBranchId);

                if (this.IsGone())
                    return;

                if (!response.Success || response.Data == null)
                {
                    MessageBox.Show(this, response.Message, "Unable to generate report",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _result = response.Data;
                ShowResult(_result);
            }
            finally
            {
                if (!this.IsGone())
                    SetBusy(false);
            }
        }

        // =========================================================
        // SHOW RESULT
        // =========================================================

        private void ShowResult(ReportResultDto r)
        {
            for (int i = 0; i < 4; i++)
            {
                if (i < r.Stats.Count)
                {
                    _tileValues[i].Text = r.Stats[i].Value;
                    _tileCaptions[i].Text = r.Stats[i].Label;
                }
            }

            lblChartTitle.Text = $"{r.Title}   {FloraTheme.Bullet}   {r.ChartTitle}";

            var points = r.ChartPoints.Select(p => (p.Label, p.Value)).ToList();

            if (r.ChartKind == "line")
            {
                lineChart.IsMoney = r.ChartIsMoney;
                lineChart.SetData(points);
                lineChart.Visible = true;
                barChart.Visible = false;
            }
            else
            {
                barChart.SetData(points, r.ChartIsMoney);
                barChart.Visible = true;
                lineChart.Visible = false;
            }

            FillGrid(r);

            lblDataTitle.Text = $"Detailed Data   {FloraTheme.Bullet}   {r.Title}  ({r.Rows.Count} row{(r.Rows.Count == 1 ? "" : "s")})";
            lblNote.Text = r.Note;
        }

        private static float[] ColumnWeights(ReportResultDto r)
        {
            var weights = new float[r.Columns.Count];

            for (int j = 0; j < weights.Length; j++)
            {
                int longest = r.Columns[j].Header.Length;

                foreach (var row in r.Rows.Take(200))
                {
                    if (j < row.Count)
                        longest = Math.Max(longest, row[j].Length);
                }

                weights[j] = Math.Max(10, Math.Min(60, longest));
            }

            return weights;
        }

        private void FillGrid(ReportResultDto r)
        {
            grid.SuspendLayout();
            grid.Columns.Clear();
            grid.Rows.Clear();

            var weights = ColumnWeights(r);

            for (int j = 0; j < r.Columns.Count; j++)
            {
                var col = new DataGridViewTextBoxColumn
                {
                    Name = "c" + j,
                    HeaderText = r.Columns[j].Header.ToUpperInvariant(),
                    FillWeight = weights[j],
                    MinimumWidth = 70,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                };

                var align = r.Columns[j].RightAligned
                    ? DataGridViewContentAlignment.MiddleRight
                    : DataGridViewContentAlignment.MiddleLeft;

                col.DefaultCellStyle.Alignment = align;
                col.HeaderCell.Style.Alignment = align;

                grid.Columns.Add(col);
            }

            foreach (var row in r.Rows)
                grid.Rows.Add(row.Cast<object>().ToArray());

            grid.ClearSelection();
            grid.ResumeLayout();
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle == null)
                return;

            if (grid.Columns[e.ColumnIndex].HeaderText != "STATUS")
                return;

            switch (e.Value?.ToString())
            {
                case "overdue":
                    e.CellStyle.ForeColor = FloraTheme.Danger;
                    e.CellStyle.Font = FloraTheme.CachedBold(9F);
                    break;
                case "pending":
                    e.CellStyle.ForeColor = FloraTheme.Warning;
                    break;
                case "current":
                case "sent":
                    e.CellStyle.ForeColor = FloraTheme.Success;
                    break;
            }
        }

        // =========================================================
        // EXPORT CSV
        // =========================================================

        private static string Csv(string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
                return "\"" + value.Replace("\"", "\"\"") + "\"";

            return value;
        }

        private static string PlainNumber(string value) =>
            value.Replace(FloraTheme.Peso, string.Empty).Replace(",", string.Empty).Trim();

        private void ExportCsv()
        {
            if (_result == null)
            {
                MessageBox.Show(this, "Generate a report first.", "Export CSV",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var r = _result;

            string safe = new string(r.Title.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

            using var dialog = new SaveFileDialog
            {
                Title = "Export report",
                Filter = "CSV file (*.csv)|*.csv",
                FileName = $"{safe}_{dtpFrom.Value:yyyyMMdd}_{dtpTo.Value:yyyyMMdd}.csv"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                var sb = new StringBuilder();

                sb.AppendLine(Csv(Brand + " - " + r.Title));
                sb.AppendLine(Csv(r.Subtitle));
                sb.AppendLine(string.Join(",", r.Stats.Select(s => Csv($"{s.Label}: {s.Value}"))));
                sb.AppendLine();

                sb.AppendLine(string.Join(",", r.Columns.Select(c => Csv(c.Header))));

                foreach (var row in r.Rows)
                {
                    var cells = row.Select((cell, j) =>
                        Csv(j < r.Columns.Count && r.Columns[j].Numeric ? PlainNumber(cell) : cell));

                    sb.AppendLine(string.Join(",", cells));
                }

                // UTF-8 with BOM so Excel shows the peso sign and accents correctly.
                File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));

                MessageBox.Show(this, "The report was saved.", "Export CSV",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (IOException ex)
            {
                MessageBox.Show(this,
                    "The file could not be saved. If it is open in Excel, close it and try again.\n\n" + ex.Message,
                    "Export CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this,
                    "You do not have permission to save in that folder. Please choose another folder.",
                    "Export CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // =========================================================
        // PRINT
        // =========================================================

        /// <summary>Report header for print and CSV: "Bloom Corner · Florafern CRM" (just the CRM without a shop).</summary>
        private string Brand =>
            string.IsNullOrWhiteSpace(_session.TenantName) ? "Florafern CRM" : $"{_session.TenantName} · Florafern CRM";

        private void PrintReport()
        {
            if (_result == null)
            {
                MessageBox.Show(this, "Generate a report first.", "Print",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var report = _result;
            int rowIndex = 0;
            bool firstPage = true;

            var document = new PrintDocument { DocumentName = report.Title };
            document.DefaultPageSettings.Landscape = report.Columns.Count > 5;

            document.BeginPrint += (_, _) =>
            {
                rowIndex = 0;
                firstPage = true;
            };

            document.PrintPage += (_, e) =>
            {
                var g = e.Graphics;
                if (g == null)
                    return;

                var margin = e.MarginBounds;
                float y = margin.Top;

                using var titleFont = new Font("Georgia", 16F, FontStyle.Bold);
                using var bold = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var normal = new Font("Segoe UI", 9F);
                using var small = new Font("Segoe UI", 8F);

                using var leftFormat = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                };

                using var rightFormat = new StringFormat
                {
                    Alignment = StringAlignment.Far,
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                };

                if (firstPage)
                {
                    g.DrawString(Brand, small, Brushes.Gray, margin.Left, y);
                    y += 18;
                    g.DrawString(report.Title, titleFont, Brushes.Black, margin.Left, y);
                    y += 32;
                    g.DrawString(report.Subtitle, normal, Brushes.Gray, margin.Left, y);
                    y += 22;
                    g.DrawString(
                        string.Join("      ", report.Stats.Select(s => $"{s.Label}: {s.Value}")),
                        small, Brushes.Black, margin.Left, y);
                    y += 28;
                    firstPage = false;
                }

                var weights = ColumnWeights(report);
                float sum = weights.Sum();
                var widths = weights.Select(w => margin.Width * w / sum).ToArray();

                const float rowHeight = 20f;

                void DrawRow(IList<string> cells, Font font, bool isHeader)
                {
                    float x = margin.Left;

                    for (int j = 0; j < widths.Length; j++)
                    {
                        string text = j < cells.Count ? cells[j] : string.Empty;

                        g.DrawString(
                            isHeader ? text.ToUpperInvariant() : text,
                            font,
                            Brushes.Black,
                            new RectangleF(x + 2, y, widths[j] - 6, rowHeight),
                            report.Columns[j].RightAligned ? rightFormat : leftFormat);

                        x += widths[j];
                    }

                    y += rowHeight;

                    if (isHeader)
                    {
                        g.DrawLine(Pens.Black, margin.Left, y, margin.Right, y);
                        y += 2;
                    }
                    else
                    {
                        g.DrawLine(Pens.LightGray, margin.Left, y, margin.Right, y);
                    }
                }

                DrawRow(report.Columns.Select(c => c.Header).ToList(), bold, true);

                while (rowIndex < report.Rows.Count && y + rowHeight <= margin.Bottom - 20)
                {
                    DrawRow(report.Rows[rowIndex], normal, false);
                    rowIndex++;
                }

                if (rowIndex >= report.Rows.Count && !string.IsNullOrWhiteSpace(report.Note))
                    g.DrawString(report.Note, small, Brushes.Gray, margin.Left, y + 8);

                e.HasMorePages = rowIndex < report.Rows.Count;
            };

            using var preview = new PrintPreviewDialog
            {
                Document = document,
                Width = 1000,
                Height = 760
            };

            preview.ShowDialog(this);
        }
    }
}
