using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// On-the-spot approval of a Florist's discount: a Manager or Owner types their own username and
    /// password at the counter. The API checks them when the sale is saved and records who approved it.
    /// </summary>
    public class ApproveDiscountForm : Form
    {
        private readonly RoundedTextBox txtUsername = new();
        private readonly RoundedTextBox txtPassword = new();
        private readonly RoundedButton btnApprove = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public string Username => txtUsername.Text.Trim();
        public string Password => txtPassword.Text;

        /// <param name="previousError">Why the last attempt was refused, shown so the approver can try again.</param>
        public ApproveDiscountForm(string customerName, string discountLabel, decimal discountPesos, string reason, string? previousError)
        {
            SuspendLayout();

            Text = "Discount Approval";
            Icon = Branding.AppIcon;
            ClientSize = new Size(440, 390);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "Manager or Owner approval",
                Font = FloraTheme.Heading(14F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            Controls.Add(new Label
            {
                Text = $"Discount: {discountLabel} ({FloraTheme.Money(discountPesos)}) for {customerName}\r\nReason: {reason}",
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Size = new Size(392, 40),
                Location = new Point(24, 54)
            });

            Controls.Add(new Label
            {
                Text = "Ask a Manager or Owner to sign in below to approve it.",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 100)
            });

            AddField("Their username", txtUsername, 130);
            AddField("Their password", txtPassword, 194);
            txtPassword.UseSystemPasswordChar = true;

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(392, 44);
            lblError.Location = new Point(24, 262);
            lblError.Text = previousError ?? string.Empty;
            lblError.Visible = !string.IsNullOrEmpty(previousError);
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 326);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnApprove.Text = "Approve Discount";
            btnApprove.Size = new Size(170, 40);
            btnApprove.Location = new Point(ClientSize.Width - 24 - 170, 326);
            FloraTheme.StylePrimary(btnApprove);
            btnApprove.Click += (_, _) =>
            {
                if (Username.Length == 0 || Password.Length == 0)
                {
                    lblError.Text = "Enter the approver's username and password.";
                    lblError.Visible = true;
                    return;
                }

                DialogResult = DialogResult.OK;
            };
            AcceptButton = btnApprove;

            Controls.Add(btnCancel);
            Controls.Add(btnApprove);

            ResumeLayout(false);
            PerformLayout();
        }

        private void AddField(string caption, RoundedTextBox box, int y)
        {
            Controls.Add(new Label
            {
                Text = caption,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, y)
            });

            box.Location = new Point(24, y + 20);
            box.Width = 392;
            Controls.Add(box);
        }
    }
}
