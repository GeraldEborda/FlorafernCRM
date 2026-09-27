#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Dashboard tile: colored icon square, big number, caption and small note.
    /// Place in: CRMFlorafern.winforms/Components/StatCard.cs
    /// </summary>
    public sealed class StatCard : CardPanel
    {
        public IconKind Icon { get; set; } = IconKind.Users;
        public Color IconBack { get; set; } = FloraTheme.SoftPurple;
        public Color IconFore { get; set; } = FloraTheme.Primary;

        public string Value { get; set; } = FloraTheme.Dash;
        public string Caption { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public Color NoteColor { get; set; } = FloraTheme.Success;

        public StatCard()
        {
            Height = 92;
        }

        public void SetValues(string value, string caption, string note = "")
        {
            Value = value;
            Caption = caption;
            Note = note;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var tile = new Rectangle(18, (Height - 46) / 2, 46, 46);

            using (var path = FloraTheme.RoundedRect(tile, 12))
            using (var brush = new SolidBrush(IconBack))
                g.FillPath(brush, path);

            IconPainter.Draw(
                g, Icon,
                new RectangleF(tile.X + 12, tile.Y + 12, 22, 22),
                IconFore, 2f);

            const TextFormatFlags flags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            int x = tile.Right + 14;
            int w = Width - x - 10;
            bool hasNote = Note.Length > 0;

            int top = hasNote ? 12 : 18;

            // Long amounts (₱1,125,850.00) and captions shrink to fit the tile before falling back to "...".
            TextRenderer.DrawText(
                g, Value, FitFont(g, Value, w, 16F, 11F, FloraTheme.CachedHeading),
                new Rectangle(x, top, w, 30), FloraTheme.TextDark, flags);

            TextRenderer.DrawText(
                g, Caption, FitFont(g, Caption, w, 9F, 7.5F, FloraTheme.CachedRegular),
                new Rectangle(x, top + 30, w, 18), FloraTheme.TextMuted, flags);

            if (hasNote)
            {
                TextRenderer.DrawText(
                    g, Note, FloraTheme.CachedRegular(8F),
                    new Rectangle(x, top + 48, w, 16), NoteColor, flags);
            }
        }

        /// <summary>Largest size from max down to min (half-point steps) at which the text fits in width.</summary>
        private static Font FitFont(Graphics g, string text, int width, float max, float min, Func<float, Font> font)
        {
            const TextFormatFlags measure = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            for (float size = max; size > min; size -= 0.5F)
            {
                if (TextRenderer.MeasureText(g, text, font(size), Size.Empty, measure).Width <= width)
                    return font(size);
            }
            return font(min);
        }
    }
}
