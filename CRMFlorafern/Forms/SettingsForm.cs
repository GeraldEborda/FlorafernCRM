using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Settings: Profile and Password are fully functional (saved through the API).
    /// Notifications and Privacy are shown for completeness, matching the prototype, but are
    /// not wired to the database yet - there is no notification-preferences table.
    /// Create it with:  new SettingsForm(apiClient, sessionContext)
    ///
    /// passwordChangeRequired: shown as its own window before the main window (a seeded account's first
    /// sign-in). Only the Password page is shown, and the window closes with OK once the password is changed.
    /// </summary>
    public class SettingsForm : Form
    {
        private readonly AccountService _service;
        private readonly SessionContext _session;
        private readonly bool _passwordChangeRequired;

        private ProfileDto? _profile;

        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly FlowLayoutPanel tabBar = new();
        private readonly RoundedButton btnTabProfile = new();
        private readonly RoundedButton btnTabPassword = new();
        private readonly RoundedButton btnTabNotifications = new();
        private readonly RoundedButton btnTabPrivacy = new();

        private readonly Panel pageProfile = new();
        private readonly Panel pagePassword = new();
        private readonly Panel pageNotifications = new();
        private readonly Panel pagePrivacy = new();

        // profile
        private readonly Panel avatar = new();
        private readonly Label lblAvatarInitials = new();
        private readonly RoundedTextBox txtFirstName = new();
        private readonly RoundedTextBox txtLastName = new();
        private readonly RoundedTextBox txtEmail = new();
        private readonly RoundedTextBox txtContact = new();
        private readonly RoundedTextBox txtRole = new();
        private readonly RoundedButton btnSaveProfile = new();
        private readonly Label lblProfileMessage = new();

        // password
        private readonly RoundedTextBox txtCurrentPassword = new();
        private readonly RoundedTextBox txtNewPassword = new();
        private readonly RoundedTextBox txtConfirmPassword = new();
        private readonly RoundedButton btnSavePassword = new();
        private readonly Label lblPasswordMessage = new();

        public SettingsForm(ApiClient api, SessionContext session, bool passwordChangeRequired = false)
        {
            _service = new AccountService(api);
            _session = session;
            _passwordChangeRequired = passwordChangeRequired;

            BuildUi();

            if (_passwordChangeRequired)
                ApplyPasswordChangeRequiredMode();
            else
                Load += async (_, _) => await LoadProfileAsync();
        }

        /// <summary>A small window with only the Password page (see the class summary).</summary>
        private void ApplyPasswordChangeRequiredMode()
        {
            Text = "Change Your Password";
            Icon = Branding.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            MinimumSize = Size.Empty;
            ClientSize = new Size(500, 450);
            Padding = new Padding(10, 0, 10, 10);

            lblTitle.Text = "Change your password";
            lblSubtitle.Text = $"Welcome, {_session.FullName}. Choose a new password to continue.";
            tabBar.Visible = false;

            SetTab(1);
            btnSavePassword.Text = "Change Password";
            AcceptButton = btnSavePassword;
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Settings";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(760, 520);
            StartPosition = FormStartPosition.CenterScreen;

            lblTitle.Text = "Settings";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblSubtitle.Text = "Manage your profile and preferences";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;
            lblSubtitle.Location = new Point(2, 46);

            var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Color.Transparent };
            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSubtitle);

            btnTabProfile.Text = "Profile";
            btnTabPassword.Text = "Password";
            btnTabNotifications.Text = "Notifications";
            btnTabPrivacy.Text = "Privacy";

            tabBar.Dock = DockStyle.Top;
            tabBar.Height = 50;
            tabBar.WrapContents = false;
            tabBar.FlowDirection = FlowDirection.LeftToRight;
            tabBar.BackColor = Color.Transparent;

            foreach (var (btn, idx) in new[] { (btnTabProfile, 0), (btnTabPassword, 1), (btnTabNotifications, 2), (btnTabPrivacy, 3) })
            {
                btn.Size = new Size(120, 38);
                btn.Margin = new Padding(0, 0, 8, 0);
                btn.Click += (_, _) => SetTab(idx);
                tabBar.Controls.Add(btn);
            }

            BuildProfilePage();
            BuildPasswordPage();
            BuildNotificationsPage();
            BuildPrivacyPage();

            var pages = new Panel { Dock = DockStyle.Fill, BackColor = FloraTheme.SoftBackground };
            pages.Controls.Add(pageProfile);
            pages.Controls.Add(pagePassword);
            pages.Controls.Add(pageNotifications);
            pages.Controls.Add(pagePrivacy);

            Controls.Add(pages);
            Controls.Add(tabBar);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();

            SetTab(0);
        }

        private void SetTab(int tab)
        {
            pageProfile.Visible = tab == 0;
            pagePassword.Visible = tab == 1;
            pageNotifications.Visible = tab == 2;
            pagePrivacy.Visible = tab == 3;

            var buttons = new[] { btnTabProfile, btnTabPassword, btnTabNotifications, btnTabPrivacy };

            for (int i = 0; i < buttons.Length; i++)
            {
                if (i == tab) FloraTheme.StylePrimary(buttons[i]);
                else FloraTheme.StyleSecondary(buttons[i]);
            }
        }

        // ---------------------------------------------------------
        // Profile
        // ---------------------------------------------------------

        private void BuildProfilePage()
        {
            pageProfile.Dock = DockStyle.Fill;
            pageProfile.BackColor = FloraTheme.SoftBackground;

            var card = new CardPanel { Location = new Point(0, 0), Size = new Size(640, 420) };

            avatar.Size = new Size(64, 64);
            avatar.Location = new Point(24, 24);
            avatar.BackColor = Color.White;
            avatar.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(FloraTheme.Primary))
                    g.FillEllipse(brush, 0, 0, 63, 63);
                TextRenderer.DrawText(
                    g, lblAvatarInitials.Text, FloraTheme.Bold(16F), avatar.ClientRectangle, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            card.Controls.Add(avatar);
            card.Controls.Add(new Label
            {
                Text = "Profile Photo",
                Font = FloraTheme.Bold(9F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(104, 34)
            });
            card.Controls.Add(new Label
            {
                Text = "Shown as your initials throughout the app.",
                ForeColor = FloraTheme.TextMuted,
                Font = FloraTheme.Regular(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(104, 56)
            });

            AddProfileField(card, "First Name", txtFirstName, 24, 108, 280);
            AddProfileField(card, "Last Name", txtLastName, 336, 108, 280);
            AddProfileField(card, "Email Address", txtEmail, 24, 180, 592);
            AddProfileField(card, "Contact Number", txtContact, 24, 252, 280);
            AddProfileField(card, "Role", txtRole, 336, 252, 280);
            txtRole.ReadOnly = true;

            btnSaveProfile.Text = "Save Profile";
            btnSaveProfile.Size = new Size(140, 40);
            btnSaveProfile.Location = new Point(24, 336);
            FloraTheme.StylePrimary(btnSaveProfile);
            btnSaveProfile.Click += BtnSaveProfile_Click;
            card.Controls.Add(btnSaveProfile);

            lblProfileMessage.AutoSize = false;
            lblProfileMessage.Size = new Size(592, 24);
            lblProfileMessage.Location = new Point(24, 384);
            lblProfileMessage.Visible = false;
            card.Controls.Add(lblProfileMessage);

            pageProfile.Controls.Add(card);
        }

        private static void AddProfileField(Control card, string label, RoundedTextBox box, int x, int y, int width)
        {
            card.Controls.Add(new Label
            {
                Text = label,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });

            box.Location = new Point(x, y + 20);
            box.Width = width;
            card.Controls.Add(box);
        }

        private async void BtnSaveProfile_Click(object? sender, EventArgs e)
        {
            string first = txtFirstName.Text.Trim();
            string last = txtLastName.Text.Trim();

            if (first.Length == 0 || last.Length == 0)
            {
                ShowProfileMessage("First and last name are required.", FloraTheme.Danger);
                return;
            }

            string email = txtEmail.Text.Trim();

            if (email.Length > 0 && !email.Contains('@'))
            {
                ShowProfileMessage("Please enter a valid email address.", FloraTheme.Danger);
                return;
            }

            btnSaveProfile.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.UpdateProfileAsync(new UpdateProfileRequest
                {
                    FirstName = first,
                    LastName = last,
                    Email = email,
                    ContactNumber = txtContact.Text.Trim()
                });

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    ShowProfileMessage(result.Message, FloraTheme.Danger);
                    return;
                }

                _profile = result.Data;
                _session.FullName = $"{first} {last}".Trim();
                UpdateAvatarInitials();

                ShowProfileMessage("Profile saved.", FloraTheme.Success);
            }
            finally
            {
                if (!this.IsGone())
                {
                    btnSaveProfile.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private void ShowProfileMessage(string text, Color color)
        {
            lblProfileMessage.Text = text;
            lblProfileMessage.ForeColor = color;
            lblProfileMessage.Visible = true;
        }

        private void UpdateAvatarInitials()
        {
            string first = txtFirstName.Text.Trim();
            string last = txtLastName.Text.Trim();

            string f = first.Length > 0 ? first.Substring(0, 1) : string.Empty;
            string l = last.Length > 0 ? last.Substring(0, 1) : string.Empty;

            lblAvatarInitials.Text = (f + l).ToUpperInvariant();
            if (lblAvatarInitials.Text.Length == 0) lblAvatarInitials.Text = "?";

            avatar.Invalidate();
        }

        // ---------------------------------------------------------
        // Password
        // ---------------------------------------------------------

        private void BuildPasswordPage()
        {
            pagePassword.Dock = DockStyle.Fill;
            pagePassword.BackColor = FloraTheme.SoftBackground;
            pagePassword.Visible = false;

            var card = new CardPanel { Location = new Point(0, 0), Size = new Size(480, 340) };

            card.Controls.Add(new Label
            {
                Text = "Change Password",
                Font = FloraTheme.Heading(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 20)
            });

            AddPasswordField(card, "Current Password", txtCurrentPassword, 24, 64);
            AddPasswordField(card, "New Password", txtNewPassword, 24, 132);
            AddPasswordField(card, "Confirm New Password", txtConfirmPassword, 24, 200);

            card.Controls.Add(new Label
            {
                Text = "At least 8 characters.",
                Font = FloraTheme.Regular(8F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 226)
            });

            btnSavePassword.Text = "Update Password";
            btnSavePassword.Size = new Size(160, 40);
            btnSavePassword.Location = new Point(24, 260);
            FloraTheme.StylePrimary(btnSavePassword);
            btnSavePassword.Click += BtnSavePassword_Click;
            card.Controls.Add(btnSavePassword);

            lblPasswordMessage.AutoSize = false;
            lblPasswordMessage.Size = new Size(432, 24);
            lblPasswordMessage.Location = new Point(24, 306);
            lblPasswordMessage.Visible = false;
            card.Controls.Add(lblPasswordMessage);

            pagePassword.Controls.Add(card);
        }

        private static void AddPasswordField(Control card, string label, RoundedTextBox box, int x, int y)
        {
            card.Controls.Add(new Label
            {
                Text = label,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });

            box.Location = new Point(x, y + 20);
            box.Width = 432;
            box.UseSystemPasswordChar = true;
            card.Controls.Add(box);
        }

        private async void BtnSavePassword_Click(object? sender, EventArgs e)
        {
            string current = txtCurrentPassword.Text;
            string next = txtNewPassword.Text;
            string confirm = txtConfirmPassword.Text;

            if (current.Length == 0)
            {
                ShowPasswordMessage("Please enter your current password.", FloraTheme.Danger);
                return;
            }

            if (next.Length < 8)
            {
                ShowPasswordMessage("The new password must be at least 8 characters.", FloraTheme.Danger);
                return;
            }

            if (next != confirm)
            {
                ShowPasswordMessage("The new password and confirmation do not match.", FloraTheme.Danger);
                return;
            }

            btnSavePassword.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.ChangePasswordAsync(new ChangePasswordRequest
                {
                    CurrentPassword = current,
                    NewPassword = next,
                    ConfirmPassword = confirm
                });

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    ShowPasswordMessage(result.Message, FloraTheme.Danger);
                    return;
                }

                txtCurrentPassword.Clear();
                txtNewPassword.Clear();
                txtConfirmPassword.Clear();

                // The API cleared MustChangePassword; the main window can open now.
                if (_passwordChangeRequired)
                {
                    DialogResult = DialogResult.OK;
                    return;
                }

                ShowPasswordMessage("Password updated.", FloraTheme.Success);
            }
            finally
            {
                if (!this.IsGone())
                {
                    btnSavePassword.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private void ShowPasswordMessage(string text, Color color)
        {
            lblPasswordMessage.Text = text;
            lblPasswordMessage.ForeColor = color;
            lblPasswordMessage.Visible = true;
        }

        // ---------------------------------------------------------
        // Notifications / Privacy (display only - not persisted yet)
        // ---------------------------------------------------------

        private void BuildNotificationsPage()
        {
            pageNotifications.Dock = DockStyle.Fill;
            pageNotifications.BackColor = FloraTheme.SoftBackground;
            pageNotifications.Visible = false;

            var card = new CardPanel { Location = new Point(0, 0), Size = new Size(560, 260) };

            card.Controls.Add(new Label
            {
                Text = "Notification Preferences",
                Font = FloraTheme.Heading(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 20)
            });

            string[] options =
            {
                "Notify me about upcoming birthdays and anniversaries",
                "Notify me about overdue customer balances",
                "Notify me when a loyalty reward is claimed"
            };

            int y = 60;

            foreach (var text in options)
            {
                card.Controls.Add(new CheckBox
                {
                    Text = text,
                    Checked = true,
                    AutoSize = true,
                    UseMnemonic = false,
                    Font = FloraTheme.Regular(9.5F),
                    Location = new Point(24, y)
                });

                y += 34;
            }

            card.Controls.Add(new Label
            {
                Text = "These preferences are not saved yet in this version.",
                Font = FloraTheme.Regular(8F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, y + 10)
            });

            pageNotifications.Controls.Add(card);
        }

        private void BuildPrivacyPage()
        {
            pagePrivacy.Dock = DockStyle.Fill;
            pagePrivacy.BackColor = FloraTheme.SoftBackground;
            pagePrivacy.Visible = false;

            var card = new CardPanel { Location = new Point(0, 0), Size = new Size(560, 220) };

            card.Controls.Add(new Label
            {
                Text = "Privacy",
                Font = FloraTheme.Heading(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 20)
            });

            card.Controls.Add(new Label
            {
                Text =
                    "Florafern CRM stores customer data (names, contact details, purchase history and " +
                    "occasion dates) only for the purposes described in the Terms & Conditions, in " +
                    "compliance with the Philippines Data Privacy Act of 2012.",
                Font = FloraTheme.Regular(9F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                UseMnemonic = false,
                Size = new Size(512, 60),
                Location = new Point(24, 56)
            });

            var btnViewTerms = new RoundedButton
            {
                Text = "View Terms & Conditions",
                Size = new Size(190, 36),
                Location = new Point(24, 130)
            };
            FloraTheme.StyleSecondary(btnViewTerms);
            btnViewTerms.Click += (_, _) =>
            {
                MessageBox.Show(
                    this,
                    "Open \"Terms & Conditions\" from the sidebar to read the full text.",
                    "Privacy",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            };

            card.Controls.Add(btnViewTerms);
            pagePrivacy.Controls.Add(card);
        }

        // =========================================================
        // LOAD
        // =========================================================

        private async System.Threading.Tasks.Task LoadProfileAsync()
        {
            UseWaitCursor = true;

            try
            {
                var result = await _service.GetProfileAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load your profile",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _profile = result.Data;

                txtFirstName.Text = _profile.FirstName;
                txtLastName.Text = _profile.LastName;
                txtEmail.Text = _profile.Email;
                txtContact.Text = _profile.ContactNumber;
                txtRole.Text = _profile.Role == "SuperAdmin" ? "Super Admin" : _profile.Role;

                UpdateAvatarInitials();
            }
            finally
            {
                if (!this.IsGone())
                    UseWaitCursor = false;
            }
        }
    }
}
