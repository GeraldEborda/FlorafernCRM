#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// White card with rounded corners and a soft border (the "card" look of the prototype).
    /// Put normal controls inside it. CornerColor must match what is behind the card.
    /// Place in: CRMFlorafern.winforms/Components/CardPanel.cs
    /// </summary>
    public class CardPanel : Panel
    {
        public int Radius { get; set; } = 10;

        /// <summary>Color shown outside the rounded corners (the page background).</summary>
        public Color CornerColor { get; set; } = FloraTheme.SoftBackground;

        public Color FillColor { get; set; } = Color.White;
        public Color BorderColor { get; set; } = FloraTheme.Border;

        public CardPanel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Color.White;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // everything is painted in OnPaint
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(CornerColor);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            using (var path = FloraTheme.RoundedRect(rect, Radius))
            using (var fill = new SolidBrush(FillColor))
            using (var pen = new Pen(BorderColor))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            base.OnPaint(e);
        }
    }
}
