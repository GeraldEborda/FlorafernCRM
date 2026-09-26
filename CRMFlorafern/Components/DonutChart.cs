#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Two-segment donut with the total in the middle and a legend underneath
    /// (the "Customer Mix" chart of the prototype).
    /// Place in: CRMFlorafern.winforms/Components/DonutChart.cs
    /// </summary>
    public sealed class DonutChart : Control
    {
        private string _labelA = "New";
        private string _labelB = "Returning";
        private int _a;
        private int _b;
        private Color _colorA = FloraTheme.Primary;
        private Color _colorB = Color.FromArgb(221, 214, 254);

        public DonutChart()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
        }

        public void SetData(string labelA, int a, Color colorA, string labelB, int b, Color colorB)
        {
            _labelA = labelA;
            _a = Math.Max(0, a);
            _colorA = colorA;
            _labelB = labelB;
            _b = Math.Max(0, b);
            _colorB = colorB;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const int legendHeight = 30;

            int size = Math.Min(Width - 20, Height - legendHeight - 10);
            if (size < 60)
                return;

            float thickness = Math.Max(14f, size * 0.15f);

            var outer = new RectangleF((Width - size) / 2f, 4, size, size);
            var ring = RectangleF.Inflate(outer, -thickness / 2f, -thickness / 2f);

            int total = _a + _b;

            using (var track = new Pen(Color.FromArgb(240, 240, 245), thickness))
                g.DrawEllipse(track, ring);

            if (total > 0)
            {
                float sweepA = 360f * _a / total;

                using (var penA = new Pen(_colorA, thickness))
                using (var penB = new Pen(_colorB, thickness))
                {
                    if (_a > 0 && _b > 0)
                    {
                        g.DrawArc(penA, ring, -90, sweepA);
                        g.DrawArc(penB, ring, -90 + sweepA, 360f - sweepA);
                    }
                    else if (_a > 0)
                    {
                        g.DrawEllipse(penA, ring);
                    }
                    else
                    {
                        g.DrawEllipse(penB, ring);
                    }
                }
            }

            // ---- centre ----
            var centre = Rectangle.Round(outer);

            TextRenderer.DrawText(
                g, total.ToString(), FloraTheme.CachedHeading(18F),
                new Rectangle(centre.X, centre.Y + centre.Height / 2 - 22, centre.Width, 28),
                FloraTheme.TextDark,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(
                g, "customers", FloraTheme.CachedRegular(8.5F),
                new Rectangle(centre.X, centre.Y + centre.Height / 2 + 6, centre.Width, 16),
                FloraTheme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // ---- legend ----
            string textA = $"{_labelA} ({_a})";
            string textB = $"{_labelB} ({_b})";

            Font font = FloraTheme.CachedRegular(8.5F);
            int wA = TextRenderer.MeasureText(textA, font).Width;
            int wB = TextRenderer.MeasureText(textB, font).Width;

            int totalWidth = 12 + wA + 24 + 12 + wB;
            int x = Math.Max(0, (Width - totalWidth) / 2);
            int y = Height - legendHeight + 8;

            using (var brushA = new SolidBrush(_colorA))
            using (var brushB = new SolidBrush(_colorB))
            {
                g.FillEllipse(brushA, x, y + 4, 8, 8);
                TextRenderer.DrawText(g, textA, font, new Point(x + 12, y), FloraTheme.TextMuted);

                int x2 = x + 12 + wA + 24;
                g.FillEllipse(brushB, x2, y + 4, 8, 8);
                TextRenderer.DrawText(g, textB, font, new Point(x2 + 12, y), FloraTheme.TextMuted);
            }
        }
    }
}
