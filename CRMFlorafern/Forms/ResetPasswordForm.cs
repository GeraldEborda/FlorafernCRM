using System;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Set a new password (asked twice): an Owner/Manager for a Manager/Florist who forgot theirs, or the
    /// Super Admin for a shop's Owner.
    /// </summary>
    public class ResetPasswordForm : Form
    {
        private readonly string _subtitle;
        private readonly Func<string, Task<ApiResult>> _reset;

        private readonly RoundedTextBox txtPassword = new();
        private readonly RoundedTextBox txtConfirm = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public ResetPasswordForm(UserService service, StaffUserDto user)
            : this($"{user.FullName} ({user.Username})",
                   async password => await service.ResetPasswordAsync(user.UserId, password))
        {
        }

        /// <param name="subtitle">Whose password is set, shown under the title.</param>
        /// <param name="reset">Sends the new password to the API.</param>
        public ResetPasswordForm(string subtitle, Func<string, Task<ApiResult>> reset)
        {
            _subtitle = subtitle;
            _reset = reset;
            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Reset Password";
            Icon = Branding.AppIcon;
            ClientSize = new Size(420, 300);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "Reset Password",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            Controls.Add(new Label
            {
                Text = _subtitle,
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(26, 52)
            });

            AddField("New Password (8+ characters)", txtPassword, 84);
            AddField("Confirm New Password", txtConfirm, 148);
            txtPassword.UseSystemPasswordChar = txtConfirm.UseSystemPasswordChar = true;

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(372, 30);
            lblError.Location = new Point(24, 208);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 244);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Set Password";
            btnSave.Size = new Size(140, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 140, 244);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private void AddField(string label, RoundedTextBox box, int y)
        {
            Controls.Add(new Label
            {
                Text = label,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, y)
            });

            box.Location = new Point(24, y + 20);
            box.Width = 372;
            Controls.Add(box);
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            if (txtPassword.Text.Length < 8)
            {
                ShowError("The new password must be at least 8 characters.");
                return;
            }

            if (txtPassword.Text != txtConfirm.Text)
            {
                ShowError("The two passwords do not match.");
                return;
            }

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _reset(txtPassword.Text);

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                DialogResult = DialogResult.OK;
            }
            finally
            {
                btnSave.Enabled = true;
                UseWaitCursor = false;
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
