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
    /// Smooth violet line chart with horizontal grid lines and month labels
    /// (the "Sales Overview" chart of the prototype).
    /// Place in: CRMFlorafern.winforms/Components/LineChart.cs
    /// </summary>
    public sealed class LineChart : Control
    {
        private List<(string Label, decimal Value)> _points = new();

        /// <summary>True: values are pesos. False: plain numbers (for example loyalty points).</summary>
        public bool IsMoney { get; set; } = true;

        public LineChart()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
        }

        public void SetData(IEnumerable<(string Label, decimal Value)> data)
        {
            _points = data.ToList();
            Invalidate();
        }

        private static decimal NiceCeiling(decimal max)
        {
            if (max <= 0)
                return 1000m;

            double m = (double)max;
            double pow = Math.Pow(10, Math.Floor(Math.Log10(m)));
            double n = m / pow;

            double nice = n <= 1 ? 1 : n <= 2 ? 2 : n <= 4 ? 4 : n <= 8 ? 8 : 10;

            return (decimal)(nice * pow);
        }

        private string AxisLabel(decimal value)
        {
            string prefix = IsMoney ? FloraTheme.Peso : string.Empty;

            return value >= 1000m
                ? prefix + (value / 1000m).ToString("0.##") + "k"
                : prefix + value.ToString("0");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var plot = new Rectangle(54, 10, Width - 54 - 16, Height - 10 - 30);
            if (plot.Width < 60 || plot.Height < 40)
                return;

            decimal max = _points.Count > 0 ? _points.Max(p => p.Value) : 0m;
            decimal top = NiceCeiling(max);

            // ---- grid + y labels ----
            using (var gridPen = new Pen(Color.FromArgb(238, 238, 244)))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - plot.Height * i / 4;
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

                    TextRenderer.DrawText(
                        g, AxisLabel(top * i / 4), FloraTheme.CachedRegular(8F),
                        new Rectangle(0, y - 9, plot.Left - 8, 18),
                        FloraTheme.TextMuted,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }

            int n = _points.Count;

            if (n == 0 || max <= 0)
            {
                TextRenderer.DrawText(
                    g, "No data for this period", FloraTheme.CachedRegular(9F),
                    plot, FloraTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            var pts = new PointF[n];

            for (int i = 0; i < n; i++)
            {
                float x = plot.Left + plot.Width * (i + 0.5f) / n;
                float y = plot.Bottom - (float)(_points[i].Value / top) * plot.Height;
                y = Math.Max(plot.Top, Math.Min(plot.Bottom, y));
                pts[i] = new PointF(x, y);

                TextRenderer.DrawText(
                    g, _points[i].Label, FloraTheme.CachedRegular(8.5F),
                    new Rectangle((int)x - 30, plot.Bottom + 6, 60, 18),
                    FloraTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            if (n == 0 || max <= 0)
                return;

            using (var linePen = new Pen(FloraTheme.Primary, 2.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            })
            {
                if (n >= 2)
                    g.DrawCurve(linePen, pts, 0.3f);
            }

            using var dotFill = new SolidBrush(Color.White);
            using var dotPen = new Pen(FloraTheme.Primary, 2.2f);

            foreach (var p in pts)
            {
                g.FillEllipse(dotFill, p.X - 4.5f, p.Y - 4.5f, 9, 9);
                g.DrawEllipse(dotPen, p.X - 4.5f, p.Y - 4.5f, 9, 9);
            }
        }
    }
}
