using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace CRMFlorafern.Theme
{
    /// <summary>
    /// Central palette + styling helpers so every Florafern screen looks the same.
    /// Palette follows the UI/UX prototype (violet) and your MainForm.
    /// Place in: CRMFlorafern.winforms/Theme/FloraTheme.cs
    /// </summary>
    public static class FloraTheme
    {
        // Unicode escapes keep the symbols safe regardless of file encoding.
        public const string Peso = "\u20B1";
        public const string Dash = "\u2014";
        public const string Bullet = "\u2022";
        public const string Ellipsis = "\u2026";
        public const string Times = "\u00D7";

        public const string FontName = "Segoe UI";

        public static readonly Color Primary = Color.FromArgb(124, 58, 237);        // violet, same as the prototype / MainForm
        public static readonly Color PrimaryDark = Color.FromArgb(39, 32, 74);      // deep ink used for headings
        public static readonly Color PrimaryHover = Color.FromArgb(109, 40, 217);
        public static readonly Color SoftBackground = Color.FromArgb(248, 248, 251);
        public static readonly Color SoftPurple = Color.FromArgb(237, 233, 254);
        public static readonly Color Border = Color.FromArgb(232, 232, 238);
        public static readonly Color TextDark = Color.FromArgb(45, 45, 55);
        public static readonly Color TextMuted = Color.FromArgb(125, 125, 135);
        public static readonly Color Success = Color.FromArgb(40, 140, 90);
        public static readonly Color SuccessSoft = Color.FromArgb(220, 252, 231);
        public static readonly Color Danger = Color.FromArgb(180, 55, 65);
        public static readonly Color Warning = Color.FromArgb(200, 110, 20);
        public static readonly Color NeutralSoft = Color.FromArgb(240, 240, 244);
        public static readonly Color NeutralText = Color.FromArgb(110, 110, 120);
        public static readonly Color RowSelected = Color.FromArgb(245, 240, 255);

        /// <summary>Serif font used for page titles and card titles (like the prototype).</summary>
        public const string HeadingFontName = "Georgia";

        public static Font Regular(float size = 9F) => new(FontName, size, FontStyle.Regular);
        public static Font Bold(float size = 9F) => new(FontName, size, FontStyle.Bold);
        public static Font Heading(float size = 16F) => new(HeadingFontName, size, FontStyle.Bold);

        // Fonts used while painting are cached (never create fonts inside OnPaint).
        private static readonly Dictionary<(string, float, FontStyle), Font> FontCache = new();

        public static Font Cached(string family, float size, FontStyle style)
        {
            lock (FontCache)
            {
                var key = (family, size, style);

                if (!FontCache.TryGetValue(key, out var font))
                {
                    font = new Font(family, size, style);
                    FontCache[key] = font;
                }

                return font;
            }
        }

        public static Font CachedRegular(float size) => Cached(FontName, size, FontStyle.Regular);
        public static Font CachedBold(float size) => Cached(FontName, size, FontStyle.Bold);
        public static Font CachedHeading(float size) => Cached(HeadingFontName, size, FontStyle.Bold);

        /// <summary>
        /// The visible background behind a control: walks up past transparent parents.
        /// Used to paint the corners of rounded controls in the right color.
        /// </summary>
        public static Color BackdropOf(Control? control)
        {
            while (control != null && control.BackColor.A == 0)
                control = control.Parent;

            return control?.BackColor ?? Color.White;
        }

        public static string Money(decimal value) =>
            Peso + value.ToString("N2", CultureInfo.CurrentCulture);

        // -----------------------------------------------------
        // BUTTONS
        // -----------------------------------------------------

        public static void StylePrimary(Button b)
        {
            b.UseVisualStyleBackColor = false;
            b.BackColor = Primary;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = PrimaryHover;
            b.Font = Bold(9F);
            b.Cursor = Cursors.Hand;
        }

        public static void StyleSecondary(Button b)
        {
            b.UseVisualStyleBackColor = false;
            b.BackColor = Color.White;
            b.ForeColor = PrimaryDark;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = SoftBackground;
            b.Font = Regular(9F);
            b.Cursor = Cursors.Hand;
        }

        public static void StyleDanger(Button b)
        {
            b.UseVisualStyleBackColor = false;
            b.BackColor = Color.White;
            b.ForeColor = Danger;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(235, 190, 195);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(253, 240, 241);
            b.Font = Regular(9F);
            b.Cursor = Cursors.Hand;
        }

        // -----------------------------------------------------
        // GRID (light header like the prototype)
        // -----------------------------------------------------

        public static void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Border;
            g.EnableHeadersVisualStyles = false;
            g.RowHeadersVisible = false;
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 38;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;

            var header = g.ColumnHeadersDefaultCellStyle;
            header.BackColor = Color.FromArgb(249, 249, 252);
            header.ForeColor = TextMuted;
            header.Font = Bold(8F);
            header.SelectionBackColor = header.BackColor;
            header.SelectionForeColor = header.ForeColor;
            header.Padding = new Padding(8, 0, 8, 0);

            var cell = g.DefaultCellStyle;
            cell.BackColor = Color.White;
            cell.ForeColor = TextDark;
            cell.Font = Regular(9F);
            cell.SelectionBackColor = RowSelected;
            cell.SelectionForeColor = TextDark;
            cell.Padding = new Padding(8, 0, 8, 0);

            g.RowTemplate.Height = 44;
        }

        // -----------------------------------------------------
        // DRAWING
        // -----------------------------------------------------

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var path = new GraphicsPath();

            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();

            return path;
        }

        public static void DrawPill(
            Graphics g,
            Rectangle bounds,
            string text,
            Color fill,
            Color fore,
            Font font)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = RoundedRect(bounds, bounds.Height / 2))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }

            g.SmoothingMode = oldMode;

            TextRenderer.DrawText(
                g,
                text,
                font,
                bounds,
                fore,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }
    }
}
