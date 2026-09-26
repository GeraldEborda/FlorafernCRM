#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// One painted row for dashboard lists: colored badge or rank circle on the left,
    /// title + subtitle, optional amount and status pill on the right, optional progress bar.
    /// Place in: CRMFlorafern.winforms/Components/ListRow.cs
    /// </summary>
    public sealed class ListRow : Control
    {
        public string LeadText { get; set; } = string.Empty;
        public Color LeadFill { get; set; } = FloraTheme.SoftPurple;
        public Color LeadFore { get; set; } = FloraTheme.Primary;
        public bool LeadRound { get; set; }

        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;

        public string RightText { get; set; } = string.Empty;
        public Color RightColor { get; set; } = FloraTheme.TextDark;

        public string PillText { get; set; } = string.Empty;
        public Color PillFill { get; set; } = FloraTheme.NeutralSoft;
        public Color PillFore { get; set; } = FloraTheme.NeutralText;

        /// <summary>0..1 draws a progress bar under the text (Top Customers).</summary>
        public float? Progress { get; set; }

        public ListRow()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            Height = 56;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const int lead = 38;
            int y0 = Progress.HasValue ? 4 : (Height - lead) / 2;

            // ---- lead badge / circle ----
            var leadRect = new Rectangle(0, y0, lead, lead);

            using (var brush = new SolidBrush(LeadFill))
            {
                if (LeadRound)
                {
                    g.FillEllipse(brush, leadRect);
                }
                else
                {
                    using var path = FloraTheme.RoundedRect(leadRect, 10);
                    g.FillPath(brush, path);
                }
            }

            TextRenderer.DrawText(
                g, LeadText, FloraTheme.CachedBold(9F), leadRect, LeadFore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // ---- right side ----
            int textLeft = lead + 12;
            int reserve = 0;

            if (RightText.Length > 0 || PillText.Length > 0)
                reserve = 130;

            if (RightText.Length > 0)
            {
                TextRenderer.DrawText(
                    g, RightText, FloraTheme.CachedBold(9.5F),
                    new Rectangle(Width - reserve, y0, reserve, 20),
                    RightColor,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            if (PillText.Length > 0)
            {
                Font pillFont = FloraTheme.CachedBold(7.5F);
                int w = TextRenderer.MeasureText(PillText, pillFont, Size.Empty,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 18;

                FloraTheme.DrawPill(
                    g,
                    new Rectangle(Width - w - 1, y0 + 21, w, 17),
                    PillText, PillFill, PillFore, pillFont);
            }

            // ---- title + subtitle ----
            int textWidth = Width - textLeft - reserve - 8;

            TextRenderer.DrawText(
                g, Title, FloraTheme.CachedBold(9.5F),
                new Rectangle(textLeft, y0, textWidth, 20),
                FloraTheme.TextDark,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            if (Subtitle.Length > 0)
            {
                TextRenderer.DrawText(
                    g, Subtitle, FloraTheme.CachedRegular(8.5F),
                    new Rectangle(textLeft, y0 + 20, textWidth, 18),
                    FloraTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            // ---- progress bar ----
            if (Progress.HasValue)
            {
                var track = new Rectangle(textLeft, Height - 12, Width - textLeft - 2, 6);
                float p = System.Math.Max(0f, System.Math.Min(1f, Progress.Value));

                using (var path = FloraTheme.RoundedRect(track, 3))
                using (var brush = new SolidBrush(FloraTheme.SoftPurple))
                    g.FillPath(brush, path);

                int fillWidth = (int)(track.Width * p);

                if (fillWidth >= 6)
                {
                    var bar = new Rectangle(track.X, track.Y, fillWidth, track.Height);

                    using var path = FloraTheme.RoundedRect(bar, 3);
                    using var brush = new SolidBrush(FloraTheme.Primary);
                    g.FillPath(brush, path);
                }
            }
            else
            {
                using var line = new Pen(Color.FromArgb(243, 243, 247));
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);
            }
        }
    }
}
