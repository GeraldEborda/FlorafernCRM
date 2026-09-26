#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Text input with a soft rounded border that turns violet when focused
    /// (replaces the square black-bordered TextBox).
    /// Works like a TextBox: Text, PlaceholderText, MaxLength, Multiline, ScrollBars,
    /// UseSystemPasswordChar, ReadOnly, Clear(), Focus(), TextChanged.
    /// Place in: CRMFlorafern.winforms/Components/RoundedTextBox.cs
    /// </summary>
    public class RoundedTextBox : Control
    {
        private readonly TextBox _tb = new();
        private bool _focused;
        private IconKind? _icon;

        public RoundedTextBox()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            TabStop = false;
            Height = 38;
            Width = 200;

            _tb.BorderStyle = BorderStyle.None;
            _tb.BackColor = Color.White;
            _tb.ForeColor = FloraTheme.TextDark;
            _tb.Font = FloraTheme.Regular(10F);

            _tb.GotFocus += (_, _) => { _focused = true; Invalidate(); };
            _tb.LostFocus += (_, _) => { _focused = false; Invalidate(); };
            _tb.TextChanged += (_, e) => OnTextChanged(e);

            Controls.Add(_tb);
            DoLayoutInner();
        }

        // -----------------------------------------------------
        // TextBox-like members
        // -----------------------------------------------------

        [AllowNull]
        public override string Text
        {
            get => _tb.Text;
            set => _tb.Text = value;
        }

        public string PlaceholderText
        {
            get => _tb.PlaceholderText;
            set => _tb.PlaceholderText = value;
        }

        public int MaxLength
        {
            get => _tb.MaxLength;
            set => _tb.MaxLength = value;
        }

        public bool Multiline
        {
            get => _tb.Multiline;
            set { _tb.Multiline = value; DoLayoutInner(); Invalidate(); }
        }

        public ScrollBars ScrollBars
        {
            get => _tb.ScrollBars;
            set => _tb.ScrollBars = value;
        }

        public bool UseSystemPasswordChar
        {
            get => _tb.UseSystemPasswordChar;
            set => _tb.UseSystemPasswordChar = value;
        }

        public bool ReadOnly
        {
            get => _tb.ReadOnly;
            set => _tb.ReadOnly = value;
        }

        /// <summary>Optional line icon shown at the left (for example a magnifier for search boxes).</summary>
        public IconKind? Icon
        {
            get => _icon;
            set { _icon = value; DoLayoutInner(); Invalidate(); }
        }

        [AllowNull]
        public override Font Font
        {
            get => base.Font;
            set
            {
                base.Font = value;
                _tb.Font = base.Font;
                DoLayoutInner();
            }
        }

        public void Clear() => _tb.Clear();

        public void SelectAll() => _tb.SelectAll();

        // -----------------------------------------------------
        // Focus goes to the inner TextBox
        // -----------------------------------------------------

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            _tb.Focus();
        }

        // -----------------------------------------------------
        // Layout + painting
        // -----------------------------------------------------

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DoLayoutInner();
        }

        private void DoLayoutInner()
        {
            int left = 12 + (_icon.HasValue ? 26 : 0);
            int width = Math.Max(10, Width - left - 12);

            _tb.Left = left;
            _tb.Width = width;

            if (_tb.Multiline)
            {
                _tb.Top = 9;
                _tb.Height = Math.Max(20, Height - 18);
            }
            else
            {
                _tb.Top = Math.Max(0, (Height - _tb.Height) / 2);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            g.Clear(FloraTheme.BackdropOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            using (var path = FloraTheme.RoundedRect(rect, 8))
            using (var fill = new SolidBrush(Enabled ? Color.White : Color.FromArgb(246, 246, 249)))
            using (var pen = new Pen(_focused ? FloraTheme.Primary : FloraTheme.Border, _focused ? 1.6f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            if (_icon.HasValue)
            {
                IconPainter.Draw(
                    g,
                    _icon.Value,
                    new RectangleF(12, (Height - 16) / 2f, 16, 16),
                    FloraTheme.TextMuted,
                    2f);
            }
        }
    }
}
