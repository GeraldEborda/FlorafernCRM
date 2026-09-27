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
    /// Simple violet bar chart with grid lines and labels (used by the Reports screen).
    /// Place in: CRMFlorafern.winforms/Components/BarChart.cs
    /// </summary>
    public sealed class BarChart : Control
    {
        private List<(string Label, decimal Value)> _data = new();

        /// <summary>True: values are pesos (axis and bar labels get the peso sign).</summary>
        public bool IsMoney { get; set; } = true;

        public BarChart()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
        }

        public void SetData(IEnumerable<(string Label, decimal Value)> data, bool isMoney)
        {
            _data = data.ToList();
            IsMoney = isMoney;
            Invalidate();
        }

        private static decimal NiceCeiling(decimal max)
        {
            if (max <= 0)
                return 4m;

            double m = (double)max;
            double pow = Math.Pow(10, Math.Floor(Math.Log10(m)));
            double n = m / pow;

            double nice = n <= 1 ? 1 : n <= 2 ? 2 : n <= 4 ? 4 : n <= 8 ? 8 : 10;

            return (decimal)(nice * pow);
        }

        private string Format(decimal value)
        {
            if (IsMoney)
            {
                return value >= 1000m
                    ? FloraTheme.Peso + (value / 1000m).ToString("0.##") + "k"
                    : FloraTheme.Peso + value.ToString("0");
            }

            return value >= 1000m
                ? (value / 1000m).ToString("0.##") + "k"
                : value.ToString("0");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 24px above the plot so the value label over the tallest bar is not cut off at the top edge.
            var plot = new Rectangle(56, 24, Width - 56 - 16, Height - 24 - 40);
            if (plot.Width < 60 || plot.Height < 40)
                return;

            decimal max = _data.Count > 0 ? _data.Max(d => d.Value) : 0m;
            decimal top = NiceCeiling(max);

            // Counts are whole numbers: keep the top a multiple of 4 so each of the 4 grid lines is a whole
            // number too (a top of 1 used to label the lines 0, 0, 1, 1, 1).
            if (!IsMoney)
                top = Math.Max(4m, Math.Ceiling(top / 4m) * 4m);

            using (var gridPen = new Pen(Color.FromArgb(238, 238, 244)))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - plot.Height * i / 4;
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

                    TextRenderer.DrawText(
                        g, Format(top * i / 4), FloraTheme.CachedRegular(8F),
                        new Rectangle(0, y - 9, plot.Left - 8, 18),
                        FloraTheme.TextMuted,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }

            int n = _data.Count;

            if (n == 0 || max <= 0)
            {
                TextRenderer.DrawText(
                    g, "No data for this period", FloraTheme.CachedRegular(9F),
                    plot, FloraTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            float slot = plot.Width / (float)n;
            float barWidth = Math.Min(56f, slot * 0.62f);

            // show every k-th label when there are many bars
            int labelStep = Math.Max(1, (int)Math.Ceiling(n / Math.Max(1.0, plot.Width / 64.0)));

            using var barBrush = new SolidBrush(FloraTheme.Primary);

            for (int i = 0; i < n; i++)
            {
                float cx = plot.Left + slot * (i + 0.5f);
                float height = (float)(_data[i].Value / top) * plot.Height;

                if (height > 0.5f)
                {
                    var bar = new RectangleF(cx - barWidth / 2f, plot.Bottom - height, barWidth, height);

                    if (bar.Height >= 8)
                    {
                        using var path = FloraTheme.RoundedRect(Rectangle.Round(bar), 4);
                        g.FillPath(barBrush, path);
                    }
                    else
                    {
                        g.FillRectangle(barBrush, bar);
                    }

                    if (n <= 9 && _data[i].Value > 0)
                    {
                        TextRenderer.DrawText(
                            g, Format(_data[i].Value), FloraTheme.CachedBold(7.5F),
                            new Rectangle((int)(cx - slot / 2), (int)(bar.Y - 18), (int)slot, 16),
                            FloraTheme.PrimaryDark,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    }
                }

                if (i % labelStep == 0)
                {
                    TextRenderer.DrawText(
                        g, _data[i].Label, FloraTheme.CachedRegular(8F),
                        new Rectangle((int)(cx - slot * labelStep / 2), plot.Bottom + 6, (int)(slot * labelStep), 30),
                        FloraTheme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.Top |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.WordBreak);
                }
            }
        }
    }
}
