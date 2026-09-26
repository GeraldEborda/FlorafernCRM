#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// "1 Customer - 2 Items - 3 Payment - 4 Loyalty - 5 Confirm" progress bar of the New Sale screen.
    /// Place in: CRMFlorafern.winforms/Components/StepIndicator.cs
    /// </summary>
    public sealed class StepIndicator : Control
    {
        private readonly string[] _labels;
        private int _current;

        public int Current
        {
            get => _current;
            set { _current = value; Invalidate(); }
        }

        public StepIndicator(params string[] labels)
        {
            _labels = labels;

            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
            Height = 36;
            Width = 620;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const int d = 26;
            int x = 0;
            int y = (Height - d) / 2;

            for (int i = 0; i < _labels.Length; i++)
            {
                bool done = i < _current;
                bool active = i == _current;

                var circle = new Rectangle(x, y, d, d);

                Color fill = done ? FloraTheme.Success : active ? FloraTheme.Primary : FloraTheme.NeutralSoft;

                using (var brush = new SolidBrush(fill))
                    g.FillEllipse(brush, circle);

                if (done)
                {
                    using var pen = new Pen(Color.White, 2.2f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    };

                    g.DrawLines(pen, new[]
                    {
                        new PointF(x + 7f, y + 13.5f),
                        new PointF(x + 11f, y + 17.5f),
                        new PointF(x + 19f, y + 9f)
                    });
                }
                else
                {
                    TextRenderer.DrawText(
                        g, (i + 1).ToString(), FloraTheme.CachedBold(9F), circle,
                        active ? Color.White : FloraTheme.NeutralText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                Font font = active ? FloraTheme.CachedBold(9F) : FloraTheme.CachedRegular(9F);
                Color textColor = active ? FloraTheme.PrimaryDark : done ? FloraTheme.Success : FloraTheme.TextMuted;

                int textWidth = TextRenderer.MeasureText(_labels[i], font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;

                TextRenderer.DrawText(
                    g, _labels[i], font,
                    new Rectangle(x + d + 8, 0, textWidth + 4, Height),
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                x += d + 8 + textWidth + 10;

                if (i < _labels.Length - 1)
                {
                    using var line = new Pen(done ? FloraTheme.Success : FloraTheme.Border, 2f);
                    g.DrawLine(line, x, Height / 2, x + 22, Height / 2);
                    x += 22 + 10;
                }
            }
        }
    }
}
