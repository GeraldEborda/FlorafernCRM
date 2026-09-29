using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.Forms;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CRMFlorafern
{
    /// <summary>
    /// Occasions &amp; Reminders: upcoming birthdays and anniversaries, filters, a month calendar,
    /// and "Send Reminder" (records the reminder as sent). Occasions with "Remind" off or a customer
    /// without marketing consent show why ("Reminders off" / "No consent") instead of a Send button.
    /// Create it with:  new OccasionsForm(apiClient, sessionContext)
    /// </summary>
    public class OccasionsForm : Form
    {
        private const string ColOccasion = "colOccasion";
        private const string ColDays = "colDays";
        private const string ColReminder = "colReminder";
        private const string ColAction = "colAction";

        private static readonly string[] Filters =
            { "All Upcoming", "Today", "This Week", "This Month", "Reminder Pending", "Reminder Sent" };

        private readonly OccasionService _service;
        private readonly CustomerService _customers;
        private readonly SessionContext _session;

        private List<OccasionReminderDto> _all = new();
        private bool _calendarMode;

        private readonly Label lblTitle = new();
        private readonly Label lblCount = new();
        private readonly RoundedButton btnList = new();
        private readonly RoundedButton btnCalendar = new();
        private readonly ChipPicker chipFilter = new(Filters, 700);
        private readonly Panel pnlChips = new();
        private readonly CardPanel cardList = new();
        private readonly CardPanel cardCalendar = new();
        private readonly DataGridView grid = new();
        private readonly OccasionCalendar calendar = new();
        private readonly Label lblMonth = new();

        private readonly Font _fName = FloraTheme.Bold(9.5F);
        private readonly Font _fSmall = FloraTheme.Regular(8F);
        private readonly Font _fPill = FloraTheme.Bold(7.5F);
        private readonly Font _fAction = FloraTheme.Bold(8F);

        public OccasionsForm(ApiClient api, SessionContext session)
        {
            _service = new OccasionService(api);
            _customers = new CustomerService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Occasions & Reminders";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;

            // ---------------- header ----------------

            lblTitle.Text = "Occasions & Reminders";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblCount.Text = "Loading" + FloraTheme.Ellipsis;
            lblCount.ForeColor = FloraTheme.TextMuted;
            lblCount.AutoSize = true;
            lblCount.UseMnemonic = false;
            lblCount.Location = new Point(2, 46);

            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblCount);

            btnList.Text = "List";
            btnList.Size = new Size(84, 38);
            btnList.Margin = new Padding(0, 0, 8, 0);
            btnList.Click += (_, _) => SetMode(false);

            btnCalendar.Text = "Calendar";
            btnCalendar.Size = new Size(104, 38);
            btnCalendar.Margin = new Padding(0);
            btnCalendar.Click += (_, _) => SetMode(true);

            var toggle = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0)
            };
            toggle.Controls.Add(btnList);
            toggle.Controls.Add(btnCalendar);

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
            header.Controls.Add(toggle, 1, 0);

            // ---------------- filter chips ----------------

            chipFilter.SingleSelect = true;
            chipFilter.BackColor = FloraTheme.SoftBackground;
            chipFilter.SelectValue("All Upcoming");
            chipFilter.Location = new Point(0, 4);
            chipFilter.SelectionChanged += (_, _) => ApplyFilter();

            pnlChips.Dock = DockStyle.Top;
            pnlChips.Height = 44;
            pnlChips.BackColor = Color.Transparent;
            pnlChips.Controls.Add(chipFilter);

            // ---------------- list card ----------------

            BuildGrid();

            cardList.Dock = DockStyle.Fill;
            cardList.Padding = new Padding(1, 1, 1, 8);
            cardList.Controls.Add(grid);

            // ---------------- calendar card ----------------

            cardCalendar.Dock = DockStyle.Fill;
            cardCalendar.Visible = false;

            lblMonth.Font = FloraTheme.Heading(14F);
            lblMonth.ForeColor = FloraTheme.TextDark;
            lblMonth.AutoSize = true;
            lblMonth.UseMnemonic = false;
            lblMonth.Location = new Point(20, 16);

            var btnPrev = MakeNav("\u2039", 0);
            var btnNext = MakeNav("\u203A", 1);
            var btnToday = MakeNav("Today", 2);

            btnPrev.Click += (_, _) => { calendar.Month = calendar.Month.AddMonths(-1); UpdateMonthLabel(); };
            btnNext.Click += (_, _) => { calendar.Month = calendar.Month.AddMonths(1); UpdateMonthLabel(); };
            btnToday.Click += (_, _) => { calendar.Month = DateTime.Today; UpdateMonthLabel(); };

            calendar.Location = new Point(1, 64);
            calendar.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            cardCalendar.Controls.Add(lblMonth);
            cardCalendar.Controls.Add(btnPrev);
            cardCalendar.Controls.Add(btnNext);
            cardCalendar.Controls.Add(btnToday);
            cardCalendar.Controls.Add(calendar);

            cardCalendar.Resize += (_, _) =>
            {
                calendar.Size = new Size(cardCalendar.Width - 2, cardCalendar.Height - 64 - 8);
                btnPrev.Location = new Point(cardCalendar.Width - 20 - 36 - 8 - 36 - 8 - 70, 14);
                btnNext.Location = new Point(cardCalendar.Width - 20 - 36 - 8 - 70, 14);
                btnToday.Location = new Point(cardCalendar.Width - 20 - 70, 14);
            };

            // Docking: first added = docked last (Fill).
            Controls.Add(cardList);
            Controls.Add(cardCalendar);
            Controls.Add(pnlChips);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();

            SetMode(false);
            UpdateMonthLabel();
        }

        private static RoundedButton MakeNav(string text, int slot)
        {
            var b = new RoundedButton
            {
                Text = text,
                Size = slot == 2 ? new Size(70, 34) : new Size(36, 34)
            };

            FloraTheme.StyleSecondary(b);
            b.Font = FloraTheme.Bold(slot == 2 ? 9F : 13F);
            return b;
        }

        private void UpdateMonthLabel() =>
            lblMonth.Text = calendar.Month.ToString("MMMM yyyy", CultureInfo.CurrentCulture);

        private void SetMode(bool calendarMode)
        {
            _calendarMode = calendarMode;

            cardList.Visible = !calendarMode;
            cardCalendar.Visible = calendarMode;
            pnlChips.Visible = !calendarMode;

            FloraTheme.StylePrimary(calendarMode ? btnCalendar : btnList);
            FloraTheme.StyleSecondary(calendarMode ? btnList : btnCalendar);

            if (calendarMode)
                cardCalendar.BringToFront();
        }

        private void BuildGrid()
        {
            FloraTheme.StyleGrid(grid);

            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.RowTemplate.Height = 66;
            grid.ColumnHeadersVisible = false;

            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColOccasion,
                HeaderText = "OCCASION",
                FillWeight = 100,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 260,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColDays,
                HeaderText = "DAYS",
                Width = 100,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColReminder,
                HeaderText = "REMINDER",
                Width = 110,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = ColAction,
                HeaderText = "ACTION",
                Width = 170,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });

            grid.CellPainting += Grid_CellPainting;
            grid.CellMouseClick += Grid_CellMouseClick;
            grid.CellMouseMove += Grid_CellMouseMove;
            grid.CellMouseLeave += (_, _) => grid.Cursor = Cursors.Default;
            grid.CellDoubleClick += Grid_CellDoubleClick;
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

                if (!result.Success)
                {
                    lblCount.Text = "Could not load occasions.";
                    MessageBox.Show(this, result.Message, "Unable to load occasions",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _all = result.Data ?? new List<OccasionReminderDto>();

                calendar.SetItems(_all.Select(o => (
                    o.OccasionDate.Month,
                    o.OccasionDate.Day,
                    o.CustomerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? o.CustomerName,
                    o.IsAnniversary)));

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
            DateTime today = DateTime.Today;

            IEnumerable<OccasionReminderDto> query = _all;

            switch (filter)
            {
                case "Today":
                    query = query.Where(o => o.DaysAway == 0);
                    break;
                case "This Week":
                    query = query.Where(o => o.DaysAway <= 7);
                    break;
                case "This Month":
                    query = query.Where(o => o.NextDate.Year == today.Year && o.NextDate.Month == today.Month);
                    break;
                case "Reminder Pending":
                    query = query.Where(o => !o.ReminderSent && o.CanSendReminder);
                    break;
                case "Reminder Sent":
                    query = query.Where(o => o.ReminderSent);
                    break;
            }

            var list = query.ToList();

            grid.SuspendLayout();
            grid.Rows.Clear();

            foreach (var o in list)
            {
                int index = grid.Rows.Add(o.CustomerName, o.DaysAway, ReminderStatus(o), string.Empty);
                grid.Rows[index].Tag = o;
            }

            grid.ClearSelection();
            grid.ResumeLayout();

            lblCount.Text = $"{list.Count} occasion{(list.Count == 1 ? "" : "s")}";
        }

        // =========================================================
        // PAINTING
        // =========================================================

        private static Rectangle ActionRect(Size cell) =>
            new(10, (cell.Height - 30) / 2, 122, 30);

        /// <summary>"sent", "pending", or "off" when no reminder can be sent (Remind off / no consent).</summary>
        private static string ReminderStatus(OccasionReminderDto o) =>
            o.ReminderSent ? "sent" : o.CanSendReminder ? "pending" : "off";

        /// <summary>The Send Reminder button is shown (and clickable) only for these rows.</summary>
        private static bool CanClickSend(OccasionReminderDto o) => !o.ReminderSent && o.CanSendReminder;

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Rows[e.RowIndex].Tag is not OccasionReminderDto o)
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
                case ColOccasion:
                    {
                        bool ann = o.IsAnniversary;

                        var badge = new Rectangle(r.X + 14, r.Y + (r.Height - 42) / 2, 42, 42);
                        var old = g.SmoothingMode;
                        g.SmoothingMode = SmoothingMode.AntiAlias;

                        using (var brush = new SolidBrush(ann ? Color.FromArgb(254, 226, 226) : Color.FromArgb(252, 231, 243)))
                            g.FillEllipse(brush, badge);

                        g.SmoothingMode = old;

                        IconPainter.Draw(
                            g, ann ? IconKind.Heart : IconKind.Cake,
                            new RectangleF(badge.X + 10, badge.Y + 10, 22, 22),
                            ann ? Color.FromArgb(220, 38, 38) : Color.FromArgb(219, 39, 119), 2f);

                        int tx = badge.Right + 14;
                        int w = Math.Max(10, r.Right - tx - 6);

                        int nameWidth = TextRenderer.MeasureText(o.CustomerName, _fName, Size.Empty,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

                        TextRenderer.DrawText(
                            g, o.CustomerName, _fName,
                            new Rectangle(tx, r.Y + 8, Math.Min(nameWidth + 2, w), 20),
                            FloraTheme.TextDark, left);

                        int pillX = tx + Math.Min(nameWidth + 2, w) + 8;
                        int pillW = TextRenderer.MeasureText(o.OccasionType, _fPill, Size.Empty,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 16;

                        if (pillX + pillW < r.Right - 4)
                        {
                            FloraTheme.DrawPill(
                                g, new Rectangle(pillX, r.Y + 10, pillW, 17), o.OccasionType,
                                FloraTheme.NeutralSoft, FloraTheme.NeutralText, _fPill);
                        }

                        string person = string.IsNullOrWhiteSpace(o.PersonAssociated) ? o.CustomerName : o.PersonAssociated!.Trim();

                        TextRenderer.DrawText(
                            g, $"{o.OccasionType} {FloraTheme.Bullet} {person}", _fSmall,
                            new Rectangle(tx, r.Y + 28, w, 16),
                            FloraTheme.TextMuted, left);

                        TextRenderer.DrawText(
                            g, $"Annual date: {o.OccasionDate:MM-dd}   {FloraTheme.Bullet}   Next: {o.NextDate:MMM d, yyyy}", _fSmall,
                            new Rectangle(tx, r.Y + 44, w, 16),
                            FloraTheme.TextMuted, left);
                        break;
                    }

                case ColDays:
                    {
                        Color fill, fore;

                        if (o.DaysAway <= 7)
                        {
                            fill = Color.FromArgb(254, 226, 226);
                            fore = Color.FromArgb(185, 28, 28);
                        }
                        else if (o.DaysAway <= 30)
                        {
                            fill = Color.FromArgb(254, 243, 199);
                            fore = Color.FromArgb(180, 83, 9);
                        }
                        else
                        {
                            fill = Color.FromArgb(240, 240, 244);
                            fore = Color.FromArgb(90, 90, 105);
                        }

                        // The box is sized from the measured text (plus padding), so it still fits when
                        // Windows display scaling (125%, 150%) makes the text bigger. It used to be a fixed
                        // 58 x 44 px, which the number overflowed at 125%.
                        const TextFormatFlags centered =
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
                        const TextFormatFlags measure = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
                        const int padX = 10, padY = 5, gap = 1;

                        Font numberFont = FloraTheme.CachedHeading(13F);
                        string number = o.DaysAway == 0 ? "Today" : o.DaysAway.ToString();
                        string unit = o.DaysAway == 1 ? "day" : "days";

                        Size numberSize = TextRenderer.MeasureText(g, number, o.DaysAway == 0 ? _fName : numberFont, Size.Empty, measure);
                        Size unitSize = o.DaysAway == 0 ? Size.Empty : TextRenderer.MeasureText(g, unit, _fSmall, Size.Empty, measure);

                        int boxW = Math.Max(58, Math.Max(numberSize.Width, unitSize.Width) + padX * 2);
                        int boxH = Math.Max(44, numberSize.Height + (o.DaysAway == 0 ? 0 : gap + unitSize.Height) + padY * 2);
                        boxW = Math.Min(boxW, r.Width - 8);
                        boxH = Math.Min(boxH, r.Height - 6);

                        var box = new Rectangle(r.X + (r.Width - boxW) / 2, r.Y + (r.Height - boxH) / 2, boxW, boxH);
                        g.SmoothingMode = SmoothingMode.AntiAlias;

                        using (var path = FloraTheme.RoundedRect(box, 10))
                        using (var brush = new SolidBrush(fill))
                            g.FillPath(brush, path);

                        if (o.DaysAway == 0)
                        {
                            TextRenderer.DrawText(g, number, _fName, box, fore, centered);
                        }
                        else
                        {
                            // Centre the number + unit block vertically inside the box.
                            int blockH = numberSize.Height + gap + unitSize.Height;
                            int top = box.Y + (box.Height - blockH) / 2;

                            TextRenderer.DrawText(g, number, numberFont,
                                new Rectangle(box.X, top, box.Width, numberSize.Height), fore, centered);

                            TextRenderer.DrawText(g, unit, _fSmall,
                                new Rectangle(box.X, top + numberSize.Height + gap, box.Width, unitSize.Height), fore, centered);
                        }
                        break;
                    }

                case ColReminder:
                    {
                        string status = ReminderStatus(o);

                        FloraTheme.DrawPill(
                            g,
                            new Rectangle(r.X + (r.Width - 66) / 2, r.Y + (r.Height - 22) / 2, 66, 22),
                            status,
                            status switch
                            {
                                "sent" => FloraTheme.SuccessSoft,
                                "pending" => Color.FromArgb(254, 243, 199),
                                _ => FloraTheme.NeutralSoft
                            },
                            status switch
                            {
                                "sent" => Color.FromArgb(22, 120, 60),
                                "pending" => Color.FromArgb(180, 83, 9),
                                _ => FloraTheme.NeutralText
                            },
                            _fPill);
                        break;
                    }

                case ColAction:
                    {
                        var rect = ActionRect(r.Size);
                        rect.Offset(r.Location);

                        if (o.ReminderSent)
                        {
                            FloraTheme.DrawPill(
                                g, rect, "Reminder sent",
                                FloraTheme.NeutralSoft, FloraTheme.NeutralText, _fAction);
                        }
                        else if (!o.CanSendReminder)
                        {
                            // "Reminders off" / "No consent": explains why instead of a Send button.
                            FloraTheme.DrawPill(
                                g, rect, o.ReminderBlockedReason ?? "Cannot send",
                                FloraTheme.NeutralSoft, FloraTheme.NeutralText, _fAction);
                        }
                        else if (!_session.Has(Feature.Actions))
                        {
                            // Micro plan: sending reminders is not included (clicking explains why).
                            FloraTheme.DrawPill(
                                g, rect, "Upgrade to send",
                                FloraTheme.NeutralSoft, FloraTheme.NeutralText, _fAction);
                        }
                        else
                        {
                            FloraTheme.DrawPill(
                                g, rect, "Send Reminder",
                                FloraTheme.Primary, Color.White, _fAction);
                        }
                        break;
                    }
            }

            e.Handled = true;
        }

        // =========================================================
        // MOUSE + ACTIONS
        // =========================================================

        private void Grid_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 ||
                grid.Columns[e.ColumnIndex].Name != ColAction ||
                grid.Rows[e.RowIndex].Tag is not OccasionReminderDto o || !CanClickSend(o))
            {
                grid.Cursor = Cursors.Default;
                return;
            }

            var rect = ActionRect(grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size);
            grid.Cursor = rect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        private async void Grid_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Columns[e.ColumnIndex].Name != ColAction)
                return;

            if (grid.Rows[e.RowIndex].Tag is not OccasionReminderDto occasion || !CanClickSend(occasion))
                return;

            var rect = ActionRect(grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Size);

            if (!rect.Contains(e.Location))
                return;

            if (!PlanGate.Allow(this, _session, Feature.Actions, "Sending reminders"))
                return;

            using var dialog = new SendReminderForm(_service, occasion, _session.TenantName);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].Name == ColAction)
                return;

            if (grid.Rows[e.RowIndex].Tag is not OccasionReminderDto o)
                return;

            using var dialog = new CustomerProfileForm(_customers, _session, o.CustomerId);
            dialog.ShowDialog(this);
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
