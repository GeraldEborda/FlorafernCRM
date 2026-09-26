#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Clickable product card of the New Sale "Items" step: name, price, "+" button and a
    /// quantity badge once the product is in the order.
    /// Place in: CRMFlorafern.winforms/Components/ProductTile.cs
    /// </summary>
    public sealed class ProductTile : Control
    {
        private bool _hover;

        /// <summary>Renamed from "ProductName" - Control already defines that property.</summary>
        public string DisplayName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }

        public ProductTile()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);

            Cursor = Cursors.Hand;
            Size = new Size(286, 60);
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            bool selected = Quantity > 0;

            using (var path = FloraTheme.RoundedRect(rect, 10))
            using (var fill = new SolidBrush(selected ? Color.FromArgb(250, 247, 255) : Color.White))
            using (var pen = new Pen(_hover || selected ? FloraTheme.Primary : FloraTheme.Border, selected ? 1.5f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            const TextFormatFlags flags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            TextRenderer.DrawText(
                g, DisplayName, FloraTheme.CachedBold(9F),
                new Rectangle(14, 8, Width - 14 - 56, 22),
                FloraTheme.TextDark, flags);

            TextRenderer.DrawText(
                g, FloraTheme.Money(Price), FloraTheme.CachedBold(9.5F),
                new Rectangle(14, 32, Width - 14 - 56, 20),
                FloraTheme.Primary, flags);

            var plus = new Rectangle(Width - 44, (Height - 30) / 2, 30, 30);

            using (var brush = new SolidBrush(_hover ? FloraTheme.Primary : FloraTheme.SoftPurple))
                g.FillEllipse(brush, plus);

            IconPainter.Draw(
                g, IconKind.Plus,
                new RectangleF(plus.X + 7, plus.Y + 7, 16, 16),
                _hover ? Color.White : FloraTheme.Primary, 2.4f);

            if (Quantity > 0)
            {
                string text = FloraTheme.Times + Quantity;
                int w = TextRenderer.MeasureText(text, FloraTheme.CachedBold(8F), Size.Empty,
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 14;

                FloraTheme.DrawPill(
                    g,
                    new Rectangle(Width - 44 - w - 6, 8, w, 18),
                    text, FloraTheme.Primary, Color.White, FloraTheme.CachedBold(8F));
            }
        }
    }
}
