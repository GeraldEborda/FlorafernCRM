#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Rounded status badge ("active", "inactive", ...).
    /// Place in: CRMFlorafern.winforms/Components/PillLabel.cs
    /// </summary>
    public sealed class PillLabel : Control
    {
        private Color _fill = FloraTheme.NeutralSoft;
        private Color _fore = FloraTheme.NeutralText;

        public PillLabel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            Font = FloraTheme.Bold(8F);
            Size = new Size(70, 22);
        }

        public void SetPill(string text, Color fill, Color fore)
        {
            _fill = fill;
            _fore = fore;
            Text = text;

            int textWidth = TextRenderer.MeasureText(text, Font).Width;
            Width = textWidth + 26;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            FloraTheme.DrawPill(
                e.Graphics,
                new Rectangle(0, 0, Width - 1, Height - 1),
                Text,
                _fill,
                _fore,
                Font);
        }
    }
}
