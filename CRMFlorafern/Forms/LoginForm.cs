using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Forms
{
    /// <summary>
    /// Sign-in screen. No "Sign in as" role picker: the role comes from the account itself.
    /// Program.cs uses it like this:
    ///     using var login = new Forms.LoginForm(api);
    ///     if (login.ShowDialog() != DialogResult.OK || login.Session is null) return;
    ///
    /// Place in: CRMFlorafern.winforms/Forms/LoginForm.cs
    /// (replaces your current LoginForm.cs - if you also have LoginForm.Designer.cs, delete it,
    ///  and keep a copy of the old file until you have tried this one.)
    /// </summary>
    public class LoginForm : Form
    {
        private readonly ApiClient _api;

        private readonly Panel pnlHero = new();
        private readonly RoundedTextBox txtUsername = new();
        private readonly RoundedTextBox txtPassword = new();
        private readonly CheckBox chkShow = new();
        private readonly RoundedButton btnSignIn = new();
        private readonly Label lblError = new();

        private readonly Bitmap _logo = Branding.LogoAt(160);
        private readonly Font _titleFont = FloraTheme.Heading(18F);
        private readonly Font _subtitleFont = FloraTheme.Regular(9F);

        /// <summary>Filled after a successful sign-in.</summary>
        public SessionContext? Session { get; private set; }

        public LoginForm(ApiClient api)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));

            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Florafern CRM \u2014 Sign In";
            Icon = Branding.AppIcon;
            ClientSize = new Size(400, 520);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            // ---------------- Hero (gradient + logo) ----------------

            pnlHero.Dock = DockStyle.Top;
            pnlHero.Height = 190;
            pnlHero.Paint += PaintHero;

            // ---------------- Form fields ----------------

            const int x = 40;
            const int w = 320;

            var lblUser = MakeLabel("Username", x, 212);
            ConfigureBox(txtUsername, x, 234, w);
            txtUsername.PlaceholderText = "Enter your username";

            var lblPass = MakeLabel("Password", x, 284);
            ConfigureBox(txtPassword, x, 306, w);
            txtPassword.UseSystemPasswordChar = true;
            txtPassword.PlaceholderText = "Enter your password";

            chkShow.Text = "Show password";
            chkShow.AutoSize = true;
            chkShow.Font = FloraTheme.Regular(8.5F);
            chkShow.ForeColor = FloraTheme.TextMuted;
            chkShow.Location = new Point(x, 352);
            chkShow.CheckedChanged += (_, _) =>
                txtPassword.UseSystemPasswordChar = !chkShow.Checked;

            btnSignIn.Text = "Sign In";
            btnSignIn.Size = new Size(w, 42);
            btnSignIn.Location = new Point(x, 386);
            FloraTheme.StylePrimary(btnSignIn);
            btnSignIn.Font = FloraTheme.Bold(10F);
            btnSignIn.Click += BtnSignIn_Click;

            lblError.AutoSize = false;
            lblError.Size = new Size(w, 58);
            lblError.Location = new Point(x, 440);
            lblError.ForeColor = FloraTheme.Danger;
            lblError.Font = FloraTheme.Regular(8.5F);
            lblError.Visible = false;

            AcceptButton = btnSignIn;

            Controls.Add(lblError);
            Controls.Add(btnSignIn);
            Controls.Add(chkShow);
            Controls.Add(txtPassword);
            Controls.Add(lblPass);
            Controls.Add(txtUsername);
            Controls.Add(lblUser);
            Controls.Add(pnlHero);

            ResumeLayout(false);
            PerformLayout();

            Shown += (_, _) => txtUsername.Focus();
        }

        private static Label MakeLabel(string text, int x, int y) => new()
        {
            Text = text,
            Font = FloraTheme.Bold(8.5F),
            ForeColor = FloraTheme.TextDark,
            AutoSize = true,
            Location = new Point(x, y)
        };

        private static void ConfigureBox(RoundedTextBox box, int x, int y, int width)
        {
            box.Location = new Point(x, y);
            box.Width = width;
            box.Font = FloraTheme.Regular(10.5F);
        }

        // =========================================================
        // HERO PAINTING
        // =========================================================

        private void PaintHero(object? sender, PaintEventArgs e)
        {
            var rect = pnlHero.ClientRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            var g = e.Graphics;

            using (var brush = new LinearGradientBrush(
                rect,
                Color.FromArgb(109, 40, 217),
                Color.FromArgb(139, 92, 246),
                LinearGradientMode.ForwardDiagonal))
            {
                g.FillRectangle(brush, rect);
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            // White disc behind the lotus so the magenta logo stays readable on violet.
            const int d = 84;
            var disc = new Rectangle((rect.Width - d) / 2, 26, d, d);

            using (var white = new SolidBrush(Color.White))
                g.FillEllipse(white, disc);

            g.DrawImage(_logo, Rectangle.Inflate(disc, -3, -3));

            TextRenderer.DrawText(
                g,
                "Florafern CRM",
                _titleFont,
                new Rectangle(0, 122, rect.Width, 30),
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(
                g,
                "Flower Shop Management System",
                _subtitleFont,
                new Rectangle(0, 152, rect.Width, 22),
                Color.FromArgb(233, 225, 255),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // =========================================================
        // SIGN IN
        // =========================================================

        private async void BtnSignIn_Click(object? sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (username.Length == 0 || password.Length == 0)
            {
                ShowError("Please enter your username and password.");
                return;
            }

            SetBusy(true);

            try
            {
                var login = await _api.LoginAsync(username, password);

                // Wrong password, shop deactivated, subscription expired, or API not running.
                if (!login.Success || login.Data is not LoginResponse result)
                {
                    ShowError(login.Message);

                    if (login.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        txtPassword.Clear();
                        txtPassword.Focus();
                    }
                    return;
                }

                _api.SetToken(result.Token);

                Session = new SessionContext
                {
                    UserId = result.UserId,
                    FullName = result.FullName,
                    Username = result.Username,
                    Role = result.Role,
                    Token = result.Token,
                    TenantId = result.TenantId,
                    TenantName = result.TenantName ?? string.Empty,
                    Tier = Enum.TryParse(result.Tier, out SubscriptionTier tier) ? tier : null,
                    BranchId = result.BranchId,
                    BranchName = result.BranchName ?? string.Empty,
                    IsBranchRestricted = result.IsBranchRestricted,
                    Features = SessionContext.ParseFeatures(result.Features),
                    MustChangePassword = result.MustChangePassword
                };

                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                ShowError("Sign-in failed: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }

        private void SetBusy(bool busy)
        {
            btnSignIn.Enabled = !busy;
            txtUsername.Enabled = !busy;
            txtPassword.Enabled = !busy;
            btnSignIn.Text = busy ? "Signing in..." : "Sign In";
            UseWaitCursor = busy;

            if (busy)
                lblError.Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _logo.Dispose();
                _titleFont.Dispose();
                _subtitleFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
