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
    /// Feedback &amp; Inquiries: Inquiry / Complaint / Feedback entries.
    /// Florists can log and view; only Owner and Manager can update status / resolve.
    /// Create it with:  new FeedbackForm(apiClient, sessionContext)
    /// </summary>
    public class FeedbackForm : Form
    {
        private const string ColEntry = "colEntry";
        private const string ColType = "colType";
        private const string ColStatus = "colStatus";
        private const string ColAction = "colAction";

        private static readonly string[] Filters = { "All", "Inquiry", "Complaint", "Feedback", "Open", "In Progress", "Resolved" };

        private readonly FeedbackService _service;
        private readonly SessionContext _session;

        private List<FeedbackListItemDto> _all = new();

        private readonly Font _fName = FloraTheme.Bold(9.5F);
        private readonly Font _fSmall = FloraTheme.Regular(8F);
        private readonly Font _fPill = FloraTheme.Bold(7.5F);
        private readonly Font _fAction = FloraTheme.Bold(8F);

        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly RoundedButton btnNew = new();
        private readonly CardPanel[] _tiles = new CardPanel[4];
        private readonly Label[] _tileValues = new Label[4];
        private readonly ChipPicker chipFilter = new(Filters, 700);
        private readonly CardPanel cardList = new();
        private readonly DataGridView grid = new();

        public FeedbackForm(ApiClient api, SessionContext session)
        {
            _service = new FeedbackService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private bool CanResolve => _session.CanManageCustomers;

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Feedback & Inquiries";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;

            lblTitle.Text = "Feedback & Inquiries";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblSubtitle.Text = "Log and track customer inquiries, complaints, and feedback";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;
            lblSubtitle.Location = new Point(2, 46);

            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblSubtitle);

            btnNew.Text = "New Entry";
            btnNew.Icon = IconKind.Plus;
            btnNew.Size = new Size(140, 40);
            btnNew.Anchor = AnchorStyles.Right;
            btnNew.Margin = new Padding(0);
            FloraTheme.StylePrimary(btnNew);
            btnNew.Click += BtnNew_Click;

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
            header.Controls.Add(btnNew, 1, 0);

            // ---- tiles ----

            var tiles = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 88,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < 4; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var captions = new[] { "Open", "In Progress", "Resolved", "Unresolved Complaints" };
            var colors = new[] { FloraTheme.Warning, FloraTheme.Primary, FloraTheme.Success, FloraTheme.Danger };
            var margins = new[]
            {
                new Padding(0, 0, 8, 8), new Padding(4, 0, 4, 8),
                new Padding(4, 0, 4, 8), new Padding(8, 0, 0, 8)
            };

            for (int i = 0; i < 4; i++)
            {
                var tile = new CardPanel { Dock = DockStyle.Fill, Margin = margins[i], Radius = 10, Padding = new Padding(0, 8, 0, 0) };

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

                tile.Controls.Add(caption);
                tile.Controls.Add(value);

                _tiles[i] = tile;
                _tileValues[i] = value;
                tiles.Controls.Add(tile, i, 0);
            }

            // ---- filter chips ----

            chipFilter.SingleSelect = true;
            chipFilter.BackColor = FloraTheme.SoftBackground;
            chipFilter.SelectValue("All");
            chipFilter.Location = new Point(0, 4);
            chipFilter.SelectionChanged += (_, _) => ApplyFilter();

            var chips = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.Transparent };
            chips.Controls.Add(chipFilter);

            // ---- grid ----

            BuildGrid();
            cardList.Dock = DockStyle.Fill;
            cardList.Padding = new Padding(1, 1, 1, 8);
            cardList.Controls.Add(grid);

            // Docking: first added = docked last (Fill).
            Controls.Add(cardList);
            Controls.Add(chips);
            Controls.Add(tiles);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildGrid()
        {
            FloraTheme.StyleGrid(grid);

            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 64;
            grid.ColumnHeadersVisible = false;

            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColEntry,
                HeaderText = "ENTRY",
                FillWeight = 100,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 300,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColType,
                HeaderText = "TYPE",
                Width = 110,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColStatus,
                HeaderText = "STATUS",
                Width = 110,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColAction,
                HeaderText = "ACTION",
                Width = 140,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                Visible = CanResolve
            });

            grid.CellPainting += Grid_CellPainting;
            grid.CellMouseClick += Grid_CellMouseClick;
            grid.CellMouseMove += Grid_CellMouseMove;
            grid.CellMouseLeave += (_, _) => grid.Cursor = Cursors.Default;
        }

        // =========================================================
        // LOAD + FILTER
        // =========================================================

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
                    MessageBox.Show(this, result.Message, "Unable to load entries",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var s = result.Data;

                _tileValues[0].Text = s.Open.ToString("N0");
                _tileValues[1].Text = s.InProgress.ToString("N0");
                _tileValues[2].Text = s.Resolved.ToString("N0");
                _tileValues[3].Text = s.Complaints.ToString("N0");

                _all = s.Items;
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

            IEnumerable<FeedbackListItemDto> query = _all;

            if (filter is "Inquiry" or "Complaint" or "Feedback")
                query = query.Where(f => f.Type == filter);
            else if (filter is "Open" or "In Progress" or "Resolved")
                query = query.Where(f => f.Status == filter);

            var list = query.ToList();

            grid.SuspendLayout();
            grid.Rows.Clear();

            foreach (var f in list)
            {
                int index = grid.Rows.Add(string.Empty, f.Type, f.Status, string.Empty);
                grid.Rows[index].Tag = f;
            }

            grid.ClearSelection();
            grid.ResumeLayout();
        }

        // =========================================================
        // PAINTING
        // =========================================================

        private static Rectangle ActionRect(Size cell) =>
            new(6, (cell.Height - 30) / 2, 128, 30);

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Rows[e.RowIndex].Tag is not FeedbackListItemDto f)
                return;

            Graphics? g = e.Graphics;
            if (g == null)
                return;

            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);

            Rectangle r = e.CellBounds;
            string col = grid.Columns[e.ColumnIndex].Name;

            const TextFormatFlags left =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            switch (col)
            {
                case ColEntry:
                    {
                        (Color back, Color fore) = TypeColors(f.Type);

                        var badge = new Rectangle(r.X + 12, r.Y + (r.Height - 34) / 2, 34, 34);
                        var old = g.SmoothingMode;
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        using (var brush = new SolidBrush(back))
                            g.FillEllipse(brush, badge);
                        g.SmoothingMode = old;

                        TextRenderer.DrawText(
                            g, f.Type.Substring(0, 1), _fName, badge, fore,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                        int tx = badge.Right + 12;
                        int w = Math.Max(10, r.Right - tx - 6);

                        TextRenderer.DrawText(
                            g, f.Subject, _fName, new Rectangle(tx, r.Y + 8, w, 20), FloraTheme.TextDark, left);

                        TextRenderer.DrawText(
                            g, $"{f.ContactName}  {FloraTheme.Bullet}  {f.CreatedAt.ToLocalTime():yyyy-MM-dd}", _fSmall,
                            new Rectangle(tx, r.Y + 28, w, 16), FloraTheme.TextMuted, left);

                        TextRenderer.DrawText(
                            g, f.Message, _fSmall,
                            new Rectangle(tx, r.Y + 44, w, 16), FloraTheme.TextMuted, left);
                        break;
                    }

                case ColType:
                    {
                        (Color back, Color fore) = TypeColors(f.Type);

                        FloraTheme.DrawPill(
                            g, new Rectangle(r.X + (r.Width - 84) / 2, r.Y + (r.Height - 22) / 2, 84, 22),
                            f.Type, back, fore, _fPill);
                        break;
                    }

                case ColStatus:
                    {
                        (Color back, Color fore) = StatusColors(f.Status);

                        FloraTheme.DrawPill(
                            g, new Rectangle(r.X + (r.Width - 90) / 2, r.Y + (r.Height - 22) / 2, 90, 22),
                            f.Status, back, fore, _fPill);
                        break;
                    }

                case ColAction:
                    {
                        if (CanResolve)
                        {
                            var rect = ActionRect(r.Size);
                            rect.Offset(r.Location);

                            bool resolved = f.Status == "Resolved";

                            FloraTheme.DrawPill(
                                g, rect, resolved ? "View" : "Update Status",
                                resolved ? FloraTheme.NeutralSoft : FloraTheme.Primary,
                                resolved ? FloraTheme.NeutralText : Color.White,
                                _fAction);
                        }
                        break;
                    }
            }

            e.Handled = true;
        }

        private static (Color Back, Color Fore) TypeColors(string type) => type switch
        {
            "Complaint" => (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28)),
            "Feedback" => (Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217)),
            _ => (Color.FromArgb(219, 234, 254), Color.FromArgb(37, 99, 235)) // Inquiry
        };

        private static (Color Back, Color Fore) StatusColors(string status) => status switch
        {
            "Resolved" => (FloraTheme.SuccessSoft, FloraTheme.Success),
            "In Progress" => (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9)),
            _ => (FloraTheme.NeutralSoft, FloraTheme.NeutralText) // Open
        };

        // =========================================================
        // MOUSE + ACTIONS
        // =========================================================

        private void Grid_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (!CanResolve || e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex].Name != ColAction)
            {
                grid.Cursor = Cursors.Default;
                return;
            }

            var rect = ActionRect(grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size);
            grid.Cursor = rect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        private async void Grid_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (!CanResolve || e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Columns[e.ColumnIndex].Name != ColAction)
                return;

            if (grid.Rows[e.RowIndex].Tag is not FeedbackListItemDto item)
                return;

            var rect = ActionRect(grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size);

            if (!rect.Contains(e.Location))
                return;

            using var dialog = new ResolveFeedbackForm(_service, item);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private async void BtnNew_Click(object? sender, EventArgs e)
        {
            using var dialog = new NewFeedbackForm(_service);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fName.Dispose();
                _fSmall.Dispose();
                _fPill.Dispose();
                _fAction.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
