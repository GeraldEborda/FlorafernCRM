#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Month calendar that shows birthdays and anniversaries (they repeat every year).
    /// Place in: CRMFlorafern.winforms/Components/OccasionCalendar.cs
    /// </summary>
    public sealed class OccasionCalendar : Control
    {
        private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        private readonly List<(int Month, int Day, string Label, bool Anniversary)> _items = new();

        public DateTime Month
        {
            get => _month;
            set
            {
                _month = new DateTime(value.Year, value.Month, 1);
                Invalidate();
            }
        }

        public OccasionCalendar()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
        }

        public void SetItems(IEnumerable<(int Month, int Day, string Label, bool Anniversary)> items)
        {
            _items.Clear();
            _items.AddRange(items);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const int headerHeight = 34;

            int daysInMonth = DateTime.DaysInMonth(_month.Year, _month.Month);
            int firstColumn = (int)_month.DayOfWeek;
            int rows = (int)Math.Ceiling((firstColumn + daysInMonth) / 7.0);

            float cellW = Width / 7f;
            float cellH = (Height - headerHeight) / (float)rows;

            string[] names = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

            using var linePen = new Pen(Color.FromArgb(238, 238, 244));

            for (int c = 0; c < 7; c++)
            {
                TextRenderer.DrawText(
                    g, names[c], FloraTheme.CachedBold(8.5F),
                    new Rectangle((int)(c * cellW), 0, (int)cellW, headerHeight),
                    FloraTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            g.DrawLine(linePen, 0, headerHeight, Width, headerHeight);

            DateTime today = DateTime.Today;

            for (int day = 1; day <= daysInMonth; day++)
            {
                int index = firstColumn + day - 1;
                int col = index % 7;
                int row = index / 7;

                var cell = new RectangleF(col * cellW, headerHeight + row * cellH, cellW, cellH);
                bool isToday = today.Year == _month.Year && today.Month == _month.Month && today.Day == day;

                if (isToday)
                {
                    using var fill = new SolidBrush(Color.FromArgb(247, 244, 255));
                    g.FillRectangle(fill, cell);
                }

                g.DrawRectangle(linePen, cell.X, cell.Y, cell.Width, cell.Height);

                TextRenderer.DrawText(
                    g, day.ToString(),
                    isToday ? FloraTheme.CachedBold(9F) : FloraTheme.CachedRegular(9F),
                    new Rectangle((int)cell.X + 8, (int)cell.Y + 4, 30, 18),
                    isToday ? FloraTheme.Primary : FloraTheme.TextDark,
                    TextFormatFlags.Left | TextFormatFlags.NoPadding);

                var todays = _items
                    .Where(i => i.Month == _month.Month && Math.Min(i.Day, daysInMonth) == day)
                    .ToList();

                int maxChips = Math.Max(0, (int)((cell.Height - 28) / 19));
                int shown = Math.Min(maxChips, todays.Count);

                for (int i = 0; i < shown; i++)
                {
                    var chip = new Rectangle((int)cell.X + 5, (int)cell.Y + 26 + i * 19, (int)cell.Width - 10, 17);
                    bool ann = todays[i].Anniversary;

                    FloraTheme.DrawPill(
                        g, chip, todays[i].Label,
                        ann ? Color.FromArgb(254, 226, 226) : Color.FromArgb(252, 231, 243),
                        ann ? Color.FromArgb(185, 28, 28) : Color.FromArgb(190, 24, 93),
                        FloraTheme.CachedBold(7F));
                }

                if (todays.Count > shown)
                {
                    TextRenderer.DrawText(
                        g, $"+{todays.Count - shown} more", FloraTheme.CachedRegular(7.5F),
                        new Rectangle((int)cell.X + 8, (int)cell.Y + 26 + shown * 19, (int)cell.Width - 12, 16),
                        FloraTheme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.NoPadding);
                }
            }
        }
    }
}
