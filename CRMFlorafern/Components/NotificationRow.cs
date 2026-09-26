#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// One notification card (tinted by type): icon, title, status pill, message, date and "View" link.
    /// Place in: CRMFlorafern.winforms/Components/NotificationRow.cs
    /// </summary>
    public sealed class NotificationRow : Control
    {
        private bool _hover;
        private bool _overLink;

        /// <summary>Birthday, Anniversary, Balance, Loyalty or System.</summary>
        public string Kind { get; set; } = "System";

        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string DateText { get; set; } = string.Empty;

        /// <summary>pending or sent (empty = no pill).</summary>
        public string Status { get; set; } = string.Empty;

        public bool Unread { get; set; }

        /// <summary>Show the "View" link.</summary>
        public bool CanView { get; set; }

        public event EventHandler? ViewClicked;
        public event EventHandler? RowClicked;

        public NotificationRow()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            Height = 80;
            TabStop = false;
        }

        private Rectangle LinkRect => new(Width - 90, 14, 76, 22);

        private (Color Fill, Color Border, Color IconBack, Color IconFore, IconKind Icon) Style() => Kind switch
        {
            "Birthday" => (Color.FromArgb(253, 242, 248), Color.FromArgb(251, 207, 232),
                           Color.FromArgb(252, 231, 243), Color.FromArgb(219, 39, 119), IconKind.Cake),
            "Anniversary" => (Color.FromArgb(254, 242, 242), Color.FromArgb(254, 202, 202),
                              Color.FromArgb(254, 226, 226), Color.FromArgb(220, 38, 38), IconKind.Heart),
            "Balance" => (Color.FromArgb(255, 251, 235), Color.FromArgb(253, 230, 138),
                          Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9), IconKind.Card),
            "Loyalty" => (Color.FromArgb(245, 243, 255), Color.FromArgb(221, 214, 254),
                          Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217), IconKind.Star),
            _ => (Color.FromArgb(249, 250, 252), Color.FromArgb(226, 232, 240),
                  Color.FromArgb(226, 232, 240), Color.FromArgb(71, 85, 105), IconKind.Bell)
        };

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            bool link = CanView && LinkRect.Contains(e.Location);

            if (link != _overLink || !_hover)
            {
                _overLink = link;
                _hover = true;
                Cursor = Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _overLink = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);

            if (CanView && LinkRect.Contains(e.Location))
                ViewClicked?.Invoke(this, EventArgs.Empty);
            else
                RowClicked?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var st = Style();
            var rect = new Rectangle(0, 0, Width - 1, Height - 4);

            using (var path = FloraTheme.RoundedRect(rect, 10))
            using (var fill = new SolidBrush(st.Fill))
            using (var pen = new Pen(_hover ? st.IconFore : st.Border, _hover ? 1.4f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            // icon
            var badge = new Rectangle(16, (rect.Height - 38) / 2, 38, 38);

            using (var brush = new SolidBrush(st.IconBack))
                g.FillEllipse(brush, badge);

            IconPainter.Draw(
                g, st.Icon,
                new RectangleF(badge.X + 9, badge.Y + 9, 20, 20),
                st.IconFore, 2f);

            const TextFormatFlags flags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            int x = badge.Right + 14;
            int rightReserve = CanView ? 100 : 16;

            // title + unread dot + status pill
            Font titleFont = FloraTheme.CachedBold(9.5F);
            int titleWidth = TextRenderer.MeasureText(Title, titleFont, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

            TextRenderer.DrawText(
                g, Title, titleFont,
                new Rectangle(x, 12, Math.Min(titleWidth + 4, Width - x - rightReserve - 130), 20),
                FloraTheme.TextDark, flags);

            int next = x + Math.Min(titleWidth + 4, Width - x - rightReserve - 130) + 8;

            if (Unread)
            {
                using var dot = new SolidBrush(FloraTheme.Primary);
                g.FillEllipse(dot, next, 18, 8, 8);
                next += 16;
            }

            if (Status.Length > 0)
            {
                bool sent = Status == "sent";
                Font pillFont = FloraTheme.CachedBold(7.5F);
                int w = TextRenderer.MeasureText(Status, pillFont, Size.Empty,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 18;

                FloraTheme.DrawPill(
                    g, new Rectangle(next, 14, w, 17), Status,
                    sent ? FloraTheme.SuccessSoft : Color.FromArgb(254, 243, 199),
                    sent ? Color.FromArgb(22, 120, 60) : Color.FromArgb(180, 83, 9),
                    pillFont);
            }

            // message + date
            TextRenderer.DrawText(
                g, Message, FloraTheme.CachedRegular(9F),
                new Rectangle(x, 34, Width - x - rightReserve, 20),
                FloraTheme.TextDark, flags);

            TextRenderer.DrawText(
                g, DateText, FloraTheme.CachedRegular(8F),
                new Rectangle(x, 54, Width - x - rightReserve, 16),
                FloraTheme.TextMuted, flags);

            // view link
            if (CanView)
            {
                TextRenderer.DrawText(
                    g, "View " + "\u2192", FloraTheme.CachedBold(8.5F), LinkRect,
                    _overLink ? FloraTheme.PrimaryHover : FloraTheme.Primary,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
