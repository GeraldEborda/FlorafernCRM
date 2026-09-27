#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Sidebar item: line icon + label, rounded highlight when hovered or active.
    /// "&amp;" in the label (Terms &amp; Conditions) is shown correctly.
    /// Place in: CRMFlorafern.winforms/Components/NavButton.cs
    /// </summary>
    public sealed class NavButton : Control
    {
        private bool _hover;
        private bool _active;

        public IconKind Icon { get; set; }

        public bool Active
        {
            get => _active;
            set { _active = value; Invalidate(); }
        }

        private bool _locked;

        /// <summary>Not included in the shop's plan: drawn muted with a small lock. It can still be clicked.</summary>
        public bool Locked
        {
            get => _locked;
            set { _locked = value; Invalidate(); }
        }

        public NavButton(string label, IconKind icon)
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);

            Text = label;
            Icon = icon;
            Cursor = Cursors.Hand;
            Size = new Size(200, 38);
            Font = FloraTheme.Regular(9.5F);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            if (_active || _hover)
            {
                using var path = FloraTheme.RoundedRect(rect, 8);
                using var brush = new SolidBrush(_active ? FloraTheme.RowSelected : Color.FromArgb(250, 249, 253));
                g.FillPath(brush, path);
            }

            Color color = _active ? FloraTheme.Primary
                : _locked ? FloraTheme.TextMuted
                : Color.FromArgb(75, 75, 92);

            IconPainter.Draw(
                g,
                Icon,
                new RectangleF(14, (Height - 18) / 2f, 18, 18),
                color,
                1.9f);

            TextRenderer.DrawText(
                g,
                Text,
                _active ? FloraTheme.CachedBold(9.5F) : Font,
                new Rectangle(44, 0, Width - 44 - 22, Height),
                color,
                TextFormatFlags.Left |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine);

            if (_locked)
            {
                IconPainter.Draw(g, IconKind.Lock, new RectangleF(Width - 22, (Height - 13) / 2f, 13, 13), color, 1.6f);
            }
            else if (_active)
            {
                using var dot = new SolidBrush(FloraTheme.Primary);
                g.FillEllipse(dot, Width - 18, Height / 2 - 3, 6, 6);
            }
        }
    }
}
