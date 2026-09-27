using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Building blocks shared by the simpler module screens (Branches, Super Admin, Subscription),
    /// so they all get the same header, cards, grids and tiles as the rest of the app.
    /// </summary>
    public static class PageKit
    {
        /// <summary>Title + muted subtitle on the left, buttons on the right. Dock: Top.</summary>
        public static TableLayoutPanel Header(string title, string subtitle, params Control[] buttons)
        {
            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

            titlePanel.Controls.Add(new Label
            {
                Text = title,
                Font = FloraTheme.Heading(20F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(0, 4)
            });

            titlePanel.Controls.Add(new Label
            {
                Text = subtitle,
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(2, 46)
            });

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 78,
                ColumnCount = 1 + buttons.Length,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            header.Controls.Add(titlePanel, 0, 0);

            for (int i = 0; i < buttons.Length; i++)
            {
                header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                buttons[i].Anchor = AnchorStyles.Right;
                buttons[i].Margin = new Padding(8, 0, 0, 0);
                header.Controls.Add(buttons[i], i + 1, 0);
            }

            return header;
        }

        /// <summary>A white card with a small caption, the content (docked Fill), and a row of buttons underneath.</summary>
        public static CardPanel Card(string caption, Control content, params Control[] buttons)
        {
            var card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(1, 1, 1, 8)
            };

            var top = new Label
            {
                Text = caption,
                Font = FloraTheme.Bold(8F),
                ForeColor = FloraTheme.TextMuted,
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(14, 12, 0, 0),
                UseMnemonic = false
            };

            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = buttons.Length > 0 ? 48 : 0,
                Padding = new Padding(12, 8, 0, 0),
                BackColor = Color.White
            };
            foreach (var b in buttons)
            {
                b.Margin = new Padding(0, 0, 8, 0);
                bar.Controls.Add(b);
            }

            content.Dock = DockStyle.Fill;

            // Docking: first added = docked last (Fill).
            card.Controls.Add(content);
            card.Controls.Add(bar);
            card.Controls.Add(top);
            return card;
        }

        /// <summary>A read-only, full-row-select grid with fill columns (header text, relative width).</summary>
        public static DataGridView Grid(params (string Header, float Weight)[] columns)
        {
            var grid = new DataGridView();
            FloraTheme.StyleGrid(grid);
            grid.AutoGenerateColumns = false;

            var headerStyle = grid.ColumnHeadersDefaultCellStyle;

            foreach (var (header, weight) in columns)
            {
                // Never let a fill column get narrower than its own header text (e.g. "CUSTOMERS" -> "CUSTOM...").
                int headerWidth = TextRenderer.MeasureText(header, headerStyle.Font ?? grid.Font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;

                grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = header,
                    FillWeight = weight,
                    MinimumWidth = headerWidth + headerStyle.Padding.Horizontal + 12,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
            }

            return grid;
        }

        /// <summary>
        /// Draws a centred message across the whole grid while it has no rows. (Putting the message in the
        /// first cell of a fake row cut it off at that column's width.)
        /// </summary>
        public static void EmptyMessage(DataGridView grid, string message)
        {
            grid.Paint += (_, e) =>
            {
                if (grid.Rows.Count > 0)
                    return;

                var area = new Rectangle(0, grid.ColumnHeadersHeight, grid.ClientSize.Width,
                    grid.ClientSize.Height - grid.ColumnHeadersHeight);
                TextRenderer.DrawText(e.Graphics, message, FloraTheme.CachedRegular(9F), area, FloraTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                    TextFormatFlags.NoPrefix);
            };
            grid.RowsAdded += (_, _) => grid.Invalidate();
            grid.RowsRemoved += (_, _) => grid.Invalidate();
        }

        /// <summary>A row of equally wide stat tiles. Dock: Top.</summary>
        public static TableLayoutPanel TileRow(params StatCard[] tiles)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                ColumnCount = tiles.Length,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            for (int i = 0; i < tiles.Length; i++)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / tiles.Length));
                tiles[i].Dock = DockStyle.Fill;
                tiles[i].Margin = new Padding(i == 0 ? 0 : 5, 0, i == tiles.Length - 1 ? 0 : 5, 10);
                row.Controls.Add(tiles[i], i, 0);
            }

            return row;
        }

        public static StatCard Tile(IconKind icon, Color back, Color fore, string caption)
        {
            var tile = new StatCard { Icon = icon, IconBack = back, IconFore = fore };
            tile.SetValues(FloraTheme.Dash, caption);
            return tile;
        }

        public static RoundedButton Button(string text, int width, bool primary = false, IconKind? icon = null)
        {
            var b = new RoundedButton { Text = text, Size = new Size(width, primary ? 40 : 36), Icon = icon };

            if (primary) FloraTheme.StylePrimary(b);
            else FloraTheme.StyleSecondary(b);

            return b;
        }

        private static readonly ToolTip ClickTips = new() { InitialDelay = 400 };

        /// <summary>
        /// Makes a tile, card or row act like a link: hand cursor, a tooltip, a highlighted border while
        /// hovered (cards), and a click anywhere on it - including its labels, charts and rows added
        /// later - runs onClick. Do not also make those children clickable, or a click would run twice.
        /// </summary>
        public static void MakeClickable(Control target, string tooltip, System.Action onClick)
        {
            var card = target as CardPanel;
            Color normalBorder = card?.BorderColor ?? Color.Empty;

            // Rows filled in after loading (e.g. BI "Top Products") join the link automatically.
            target.ControlAdded += (_, e) => { if (e.Control != null) Hook(e.Control); };

            void Hook(Control c)
            {
                c.Cursor = Cursors.Hand;
                c.Click += (_, _) => onClick();
                ClickTips.SetToolTip(c, tooltip);

                if (card != null)
                {
                    c.MouseEnter += (_, _) => SetHover(true);
                    c.MouseLeave += (_, _) =>
                    {
                        // Moving onto a child label also raises MouseLeave; only un-highlight when truly outside.
                        if (!card.ClientRectangle.Contains(card.PointToClient(Cursor.Position)))
                            SetHover(false);
                    };
                }

                foreach (Control child in c.Controls)
                    Hook(child);
            }

            void SetHover(bool on)
            {
                card!.BorderColor = on ? FloraTheme.Primary : normalBorder;
                card.Invalidate();
            }

            Hook(target);
        }

        /// <summary>
        /// Width available for content in a scrolling panel, keeping room for the vertical scrollbar even
        /// before it appears. Laying out to the full client width made content 17px too wide as soon as the
        /// vertical scrollbar showed up, which added a needless horizontal scrollbar.
        /// </summary>
        public static int UsableWidth(ScrollableControl panel) =>
            panel.ClientSize.Width - (panel.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth);

        /// <summary>Standard page setup for a module shown inside MainForm.</summary>
        public static void SetupPage(Form form, string title)
        {
            form.Text = title;
            form.BackColor = FloraTheme.SoftBackground;
            form.Font = FloraTheme.Regular(9F);
            form.Padding = new Padding(4, 0, 4, 4);
            form.ClientSize = new Size(1080, 680);
        }
    }
}
