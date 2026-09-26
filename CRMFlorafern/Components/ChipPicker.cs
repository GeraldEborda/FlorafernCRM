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
    /// Wrapping row of rounded, clickable chips (like "Preferred Flower Types" in the prototype).
    /// The chips measure their own text, so nothing is cut off at any display scaling.
    /// Values are stored as comma-separated text, e.g. "Roses, Tulips".
    /// Older free-text values that do not match a chip are kept and saved back,
    /// so no existing data is lost.
    /// Place in: CRMFlorafern.winforms/Components/ChipPicker.cs  (replaces the previous version)
    /// </summary>
    public sealed class ChipPicker : Control
    {
        private const int ChipHeight = 30;
        private const int HorizontalPadding = 14;
        private const int Gap = 8;

        private const TextFormatFlags MeasureFlags =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        private readonly List<string> _options;
        private readonly HashSet<int> _selected = new();
        private readonly List<string> _extra = new();
        private readonly List<Rectangle> _rects = new();
        private int _hover = -1;

        /// <summary>When true only one chip can be selected (like radio buttons).</summary>
        public bool SingleSelect { get; set; }

        /// <summary>Raised when the user clicks a chip.</summary>
        public event EventHandler? SelectionChanged;

        public ChipPicker(IEnumerable<string> options, int width)
        {
            _options = options.ToList();

            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
            Font = FloraTheme.Regular(9F);
            BackColor = Color.White;

            Width = width;
            Height = ComputeLayout(width);
        }

        private int ComputeLayout(int width)
        {
            _rects.Clear();

            int x = 0;
            int y = 0;

            foreach (string option in _options)
            {
                int w = TextRenderer.MeasureText(option, Font, Size.Empty, MeasureFlags).Width
                        + HorizontalPadding * 2;

                if (x > 0 && x + w > width)
                {
                    x = 0;
                    y += ChipHeight + Gap;
                }

                _rects.Add(new Rectangle(x, y, w, ChipHeight));
                x += w + Gap;
            }

            return y + ChipHeight + 2;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ComputeLayout(Width);
            Invalidate();
        }

        // -----------------------------------------------------
        // Mouse
        // -----------------------------------------------------

        private int HitTest(Point p)
        {
            for (int i = 0; i < _rects.Count; i++)
                if (_rects[i].Contains(p))
                    return i;

            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int hit = HitTest(e.Location);

            if (hit != _hover)
            {
                _hover = hit;
                Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (_hover != -1)
            {
                _hover = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);

            int hit = HitTest(e.Location);
            if (hit < 0)
                return;

            if (SingleSelect)
            {
                _selected.Clear();
                _selected.Add(hit);
            }
            else if (!_selected.Remove(hit))
            {
                _selected.Add(hit);
            }

            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        // -----------------------------------------------------
        // Painting
        // -----------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            for (int i = 0; i < _options.Count && i < _rects.Count; i++)
            {
                Rectangle r = _rects[i];
                bool on = _selected.Contains(i);
                bool hover = i == _hover;

                Color fill = on ? FloraTheme.Primary : hover ? FloraTheme.SoftPurple : Color.White;
                Color line = on ? FloraTheme.Primary : hover ? FloraTheme.Primary : FloraTheme.Border;
                Color fore = on ? Color.White : FloraTheme.TextDark;

                var body = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);

                using (var path = FloraTheme.RoundedRect(body, ChipHeight / 2))
                using (var brush = new SolidBrush(fill))
                using (var pen = new Pen(line))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }

                TextRenderer.DrawText(
                    g,
                    _options[i],
                    Font,
                    r,
                    fore,
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding |
                    TextFormatFlags.NoPrefix |
                    TextFormatFlags.SingleLine);
            }
        }

        // -----------------------------------------------------
        // Values
        // -----------------------------------------------------

        public void SetFromCsv(string? csv)
        {
            _selected.Clear();
            _extra.Clear();

            if (!string.IsNullOrWhiteSpace(csv))
            {
                var parts = csv.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries);

                foreach (string raw in parts)
                {
                    int index = _options.FindIndex(o =>
                        string.Equals(o, raw, StringComparison.OrdinalIgnoreCase));

                    if (index >= 0)
                        _selected.Add(index);
                    else if (!_extra.Contains(raw, StringComparer.OrdinalIgnoreCase))
                        _extra.Add(raw);
                }
            }

            Invalidate();
        }

        /// <summary>The selected chip in single-select mode (empty if none).</summary>
        public string SelectedValue =>
            _selected.Count == 0 ? string.Empty : _options[_selected.Min()];

        public void SelectValue(string value)
        {
            int index = _options.FindIndex(o => string.Equals(o, value, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
                return;

            if (SingleSelect)
                _selected.Clear();

            _selected.Add(index);
            Invalidate();
        }

        public string ToCsv()
        {
            var chosen = _options
                .Where((_, index) => _selected.Contains(index))
                .Concat(_extra);

            return string.Join(", ", chosen);
        }
    }
}
