using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Terms &amp; Conditions.
    ///
    /// Two ways to use it:
    ///  - Blocking mode (right after login, when the account has not agreed yet):
    ///        using var terms = new TermsForm(api, blockingMode: true);
    ///        if (terms.ShowDialog() != DialogResult.OK) { /* user signed out instead */ }
    ///    The person must tick the box and click "I Agree &amp; Continue", or click "Sign Out".
    ///
    ///  - Normal module (opened from the sidebar, after the account has already agreed):
    ///        new TermsForm(api, blockingMode: false)
    ///    Shown the same way as any other MainForm module (TopLevel = false).
    ///
    /// </summary>
    public class TermsForm : Form
    {
        private readonly AccountService _service;
        private readonly bool _blockingMode;

        private TermsDto? _terms;

        private readonly Label lblTitle = new();
        private readonly Label lblVersion = new();
        private readonly PillLabel pillAgreed = new();
        private readonly CardPanel cardBody = new();
        private readonly Panel pnlSections = new();
        private readonly CheckBox chkAgree = new();
        private readonly Label lblConfirmed = new();
        private readonly RoundedButton btnAgree = new();
        private readonly RoundedButton btnSignOut = new();

        /// <summary>Raised (blocking mode only) when the person clicks "Sign Out" instead of agreeing.</summary>
        public event EventHandler? SignOutRequested;

        public TermsForm(ApiClient api, bool blockingMode)
        {
            _service = new AccountService(api);
            _blockingMode = blockingMode;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Terms & Conditions";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            if (_blockingMode)
            {
                Icon = Branding.AppIcon;
                ClientSize = new Size(760, 640);
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterScreen;

                var topBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Color.White };

                var logo = new PictureBox
                {
                    Image = Branding.LogoAt(64),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Size = new Size(30, 30),
                    Location = new Point(20, 13),
                    BackColor = Color.Transparent
                };

                var lblBrand = new Label
                {
                    Text = "Florafern CRM",
                    Font = FloraTheme.Bold(11F),
                    ForeColor = FloraTheme.Primary,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(58, 18)
                };

                topBar.Controls.Add(logo);
                topBar.Controls.Add(lblBrand);

                topBar.Paint += (_, e) =>
                {
                    using var pen = new Pen(FloraTheme.Border);
                    e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
                };

                Controls.Add(topBar);
            }
            else
            {
                Padding = new Padding(4, 0, 4, 4);
                ClientSize = new Size(1080, 680);
                MinimumSize = new Size(760, 500);
                StartPosition = FormStartPosition.CenterScreen;
            }

            int contentTop = _blockingMode ? 56 : 0;

            var content = new Panel
            {
                Location = new Point(0, contentTop),
                Size = new Size(ClientSize.Width, ClientSize.Height - contentTop),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = FloraTheme.SoftBackground,
                Padding = new Padding(24, 20, 24, 20)
            };

            lblTitle.Text = "Terms & Conditions";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 0);

            lblVersion.ForeColor = FloraTheme.TextMuted;
            lblVersion.AutoSize = true;
            lblVersion.UseMnemonic = false;
            lblVersion.Location = new Point(2, 34);

            pillAgreed.Location = new Point(0, 6);
            pillAgreed.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pillAgreed.Visible = false;

            cardBody.Location = new Point(0, 66);
            cardBody.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            pnlSections.AutoScroll = true;
            pnlSections.BackColor = Color.White;
            cardBody.Controls.Add(pnlSections);

            content.Controls.Add(lblTitle);
            content.Controls.Add(lblVersion);
            content.Controls.Add(pillAgreed);
            content.Controls.Add(cardBody);
            content.Resize += (_, _) => LayoutContent(content);

            Controls.Add(content);

            LayoutContent(content);

            ResumeLayout(false);
            PerformLayout();
        }

        private void LayoutContent(Panel content)
        {
            // A Panel's Padding does not move children placed by Location, so offset them by it here
            // (they used to sit flush against the left edge with a double gap on the right).
            int left = content.Padding.Left, top = content.Padding.Top;
            int w = Math.Max(500, content.ClientSize.Width - content.Padding.Horizontal);
            int h = content.ClientSize.Height - content.Padding.Vertical;

            lblTitle.Location = new Point(left, top);
            lblVersion.Location = new Point(left + 2, top + 34);
            pillAgreed.Location = new Point(left + w - pillAgreed.Width, top + 6);

            cardBody.Location = new Point(left, top + 66);
            cardBody.Size = new Size(w, Math.Max(160, h - 66));
            pnlSections.Location = new Point(1, 1);
            pnlSections.Size = new Size(cardBody.Width - 2, cardBody.Height - 2);
        }

        private void BuildFooterControls()
        {
            chkAgree.Text = "I have read and agree to the Florafern CRM Terms and Conditions. " +
                             "I confirm that I will use the platform in compliance with the Philippines " +
                             "Data Privacy Act of 2012 and handle all customer data responsibly.";
            chkAgree.Font = FloraTheme.Regular(9F);
            chkAgree.ForeColor = FloraTheme.TextDark;
            chkAgree.AutoSize = false;
            chkAgree.UseMnemonic = false;
            chkAgree.CheckedChanged += (_, _) => btnAgree.Enabled = chkAgree.Checked;

            btnSignOut.Text = "Sign Out";
            btnSignOut.Size = new Size(110, 34);
            FloraTheme.StyleSecondary(btnSignOut);
            btnSignOut.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                SignOutRequested?.Invoke(this, EventArgs.Empty);
            };

            btnAgree.Text = "I Agree & Continue";
            btnAgree.Size = new Size(180, 34);
            btnAgree.Enabled = false;
            FloraTheme.StylePrimary(btnAgree);
            btnAgree.Click += BtnAgree_Click;
        }

        // =========================================================
        // LOAD
        // =========================================================

        private async System.Threading.Tasks.Task LoadAsync()
        {
            UseWaitCursor = true;

            try
            {
                var result = await _service.GetTermsAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(
                        this,
                        string.IsNullOrWhiteSpace(result.Message) ? "Unable to load the Terms & Conditions." : result.Message,
                        "Terms & Conditions",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);

                    return;
                }

                _terms = result.Data;
                ShowTerms(_terms);
            }
            finally
            {
                if (!this.IsGone())
                    UseWaitCursor = false;
            }
        }

        private void ShowTerms(TermsDto terms)
        {
            lblVersion.Text = $"Version {terms.Version}  {FloraTheme.Bullet}  Effective {terms.EffectiveDate}";

            if (terms.TermsAgreed)
            {
                pillAgreed.SetPill("\u2713 Agreed", FloraTheme.SuccessSoft, FloraTheme.Success);
                pillAgreed.Visible = true;
            }

            pnlSections.SuspendLayout();
            pnlSections.Controls.Clear();

            int y = 20;
            int w = Math.Max(300, pnlSections.Width - 40);

            pnlSections.Controls.Add(new Label
            {
                Text = "Florafern CRM \u2014 Terms of Service",
                Font = FloraTheme.Bold(11F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, y)
            });

            pnlSections.Controls.Add(new Label
            {
                Text = "Governs the use of the Florafern CRM platform",
                Font = FloraTheme.Regular(8.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, y + 20)
            });

            y += 56;

            foreach (var section in terms.Sections)
            {
                pnlSections.Controls.Add(new Label
                {
                    Text = section.Heading,
                    Font = FloraTheme.Bold(9.5F),
                    ForeColor = FloraTheme.TextDark,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(20, y)
                });

                y += 22;

                var body = new Label
                {
                    Text = section.Body,
                    Font = FloraTheme.Regular(9F),
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = false,
                    UseMnemonic = false,
                    Size = new Size(w, 70),
                    Location = new Point(20, y)
                };

                pnlSections.Controls.Add(body);
                y += 84;
            }

            if (_blockingMode)
            {
                y += 6;

                if (terms.TermsAgreed)
                {
                    chkAgree.Checked = true;
                    chkAgree.Enabled = false;
                }

                pnlSections.Controls.Add(chkAgree);
                chkAgree.Location = new Point(20, y);
                chkAgree.Size = new Size(w, 44);

                y += 50;

                if (terms.TermsAgreed && terms.TermsAgreedAt.HasValue)
                {
                    var banner = new Label
                    {
                        Text = $"\u2713 Agreement recorded on {terms.TermsAgreedAt.Value.ToLocalTime():MMMM d, yyyy}.",
                        Font = FloraTheme.Regular(9F),
                        ForeColor = FloraTheme.Success,
                        BackColor = FloraTheme.SuccessSoft,
                        AutoSize = false,
                        UseMnemonic = false,
                        Size = new Size(w, 30),
                        Location = new Point(20, y)
                    };

                    pnlSections.Controls.Add(banner);
                }

                pnlSections.Controls.Add(btnSignOut);
                pnlSections.Controls.Add(btnAgree);
                btnSignOut.Location = new Point(20, y + 40);
                btnAgree.Location = new Point(Math.Max(220, w - btnAgree.Width + 20), y + 40);
                btnAgree.Enabled = chkAgree.Checked;
            }
            else if (!terms.TermsAgreed)
            {
                // Reached the module without having agreed yet (edge case) - let them agree here too.
                chkAgree.Checked = false;
                chkAgree.Enabled = true;

                pnlSections.Controls.Add(chkAgree);
                chkAgree.Location = new Point(20, y);
                chkAgree.Size = new Size(w, 44);

                pnlSections.Controls.Add(btnAgree);
                btnAgree.Text = "I Agree";
                btnAgree.Size = new Size(140, 34);
                btnAgree.Location = new Point(20, y + 50);
                btnAgree.Enabled = false;
            }

            pnlSections.ResumeLayout();
        }

        private async void BtnAgree_Click(object? sender, EventArgs e)
        {
            btnAgree.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.AgreeToTermsAsync();

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    MessageBox.Show(this, result.Message, "Terms & Conditions",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    btnAgree.Enabled = chkAgree.Checked;
                    return;
                }

                if (_blockingMode)
                {
                    DialogResult = DialogResult.OK;
                }
                else
                {
                    _terms = result.Data;
                    if (_terms != null)
                        ShowTerms(_terms);
                }
            }
            finally
            {
                if (!this.IsGone())
                    UseWaitCursor = false;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // Created once here; ShowTerms() places them inside the scrolling terms panel once the text has
            // loaded, so the button sits right after the last section. Needed in the Terms module too, not
            // just the sign-in prompt: without it the module's "I Agree" button had no click handler.
            BuildFooterControls();
        }
    }
}
