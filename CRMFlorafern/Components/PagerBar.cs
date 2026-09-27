#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// "‹ Previous   Page 2 of 12 · 287 transactions   Next ›" under a grid. Dock it to the bottom of
    /// the grid's card, call SetState after each load and handle PageRequested.
    /// </summary>
    public sealed class PagerBar : Panel
    {
        private readonly RoundedButton btnPrev = new();
        private readonly RoundedButton btnNext = new();
        private readonly Label lblInfo = new();

        private int _page = 1;
        private int _totalPages = 1;

        /// <summary>Raised with the page the user wants to see.</summary>
        public event Action<int>? PageRequested;

        public PagerBar()
        {
            Dock = DockStyle.Bottom;
            Height = 48;
            BackColor = Color.White;
            Padding = new Padding(12, 6, 12, 6);

            btnPrev.Text = "‹  Previous";
            btnNext.Text = "Next  ›";

            foreach (var b in new[] { btnPrev, btnNext })
            {
                b.Size = new Size(110, 34);
                FloraTheme.StyleSecondary(b);
            }

            btnPrev.Dock = DockStyle.Left;
            btnNext.Dock = DockStyle.Right;
            btnPrev.Click += (_, _) => { if (_page > 1) PageRequested?.Invoke(_page - 1); };
            btnNext.Click += (_, _) => { if (_page < _totalPages) PageRequested?.Invoke(_page + 1); };

            lblInfo.Dock = DockStyle.Fill;
            lblInfo.TextAlign = ContentAlignment.MiddleCenter;
            lblInfo.ForeColor = FloraTheme.TextMuted;
            lblInfo.UseMnemonic = false;

            // Fill first (docked last).
            Controls.Add(lblInfo);
            Controls.Add(btnPrev);
            Controls.Add(btnNext);

            SetState(1, 1, 0, "rows");
        }

        public void SetState(int page, int totalPages, int totalCount, string noun)
        {
            _page = page;
            _totalPages = Math.Max(1, totalPages);

            btnPrev.Enabled = _page > 1;
            btnNext.Enabled = _page < _totalPages;

            lblInfo.Text = totalCount == 0
                ? $"No {noun}"
                : $"Page {_page:N0} of {_totalPages:N0}  {FloraTheme.Bullet}  {totalCount:N0} {noun}";
        }
    }
}
