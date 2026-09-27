#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// A normal Button that draws itself with rounded corners.
    /// Use FloraTheme.StylePrimary / StyleSecondary / StyleDanger on it as before.
    /// Text with "&amp;" (like "Terms &amp; Conditions") is drawn as-is.
    /// Place in: CRMFlorafern.winforms/Components/RoundedButton.cs
    /// </summary>
    public class RoundedButton : Button
    {
        private bool _hover;
        private bool _down;

        public int Radius { get; set; } = 8;

        /// <summary>Optional line icon drawn before the text.</summary>
        public IconKind? Icon { get; set; }

        public RoundedButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            Color fill = BackColor;

            if (!Enabled)
                fill = ControlPaint.Light(BackColor, 0.6f);
            else if (_down && !FlatAppearance.MouseDownBackColor.IsEmpty)
                fill = FlatAppearance.MouseDownBackColor;
            else if (_hover && !FlatAppearance.MouseOverBackColor.IsEmpty)
                fill = FlatAppearance.MouseOverBackColor;

            using (var path = FloraTheme.RoundedRect(rect, Radius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);

                if (FlatAppearance.BorderSize > 0)
                {
                    using var pen = new Pen(FlatAppearance.BorderColor, FlatAppearance.BorderSize);
                    g.DrawPath(pen, path);
                }
            }

            Color fore = Enabled ? ForeColor : Color.FromArgb(150, ForeColor);

            const TextFormatFlags flags =
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix;

            if (Icon.HasValue)
            {
                const int iconSize = 16;
                const int gap = 8;

                // Measure WITHOUT EndEllipsis: with it (and no size limit) the measured width comes out far too
                // small, which centred icon + text for a short label and cut the real text off with "...".
                int textWidth = string.IsNullOrEmpty(Text)
                    ? 0
                    : TextRenderer.MeasureText(g, Text, Font, Size.Empty,
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;

                int total = iconSize + (textWidth > 0 ? gap + textWidth : 0);
                int x = Math.Max(6, (Width - total) / 2);

                IconPainter.Draw(
                    g,
                    Icon.Value,
                    new RectangleF(x, (Height - iconSize) / 2f, iconSize, iconSize),
                    fore,
                    2.1f);

                if (textWidth > 0)
                {
                    TextRenderer.DrawText(
                        g, Text, Font,
                        new Rectangle(x + iconSize + gap, 0, Math.Max(1, Width - x - iconSize - gap), Height),
                        fore,
                        flags | TextFormatFlags.Left);
                }
            }
            else
            {
                TextRenderer.DrawText(
                    g, Text, Font,
                    new Rectangle(6, 0, Math.Max(1, Width - 12), Height),
                    fore,
                    flags | TextFormatFlags.HorizontalCenter);
            }
        }
    }
}
