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
    /// Review the reminder message for an occasion, copy it, and record it as sent.
    /// (Florafern does not send SMS or email by itself - the team sends the message and records it here.)
    /// Place in: CRMFlorafern.winforms/Forms/SendReminderForm.cs
    /// </summary>
    public class SendReminderForm : Form
    {
        private readonly OccasionService _service;
        private readonly OccasionReminderDto _occasion;

        private readonly RoundedTextBox txtMessage = new();
        private readonly RoundedButton btnSend = new();
        private readonly RoundedButton btnCopy = new();
        private readonly RoundedButton btnCancel = new();

        public SendReminderForm(OccasionService service, OccasionReminderDto occasion)
        {
            _service = service;
            _occasion = occasion;

            BuildUi();
        }

        private static string DaysText(int days) =>
            days <= 0 ? "today" : days == 1 ? "tomorrow" : $"in {days} days";

        private string DefaultMessage()
        {
            string first = _occasion.CustomerName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

            if (_occasion.IsAnniversary)
            {
                return $"Hi {first}! Wishing you a happy anniversary from all of us at Florafern. " +
                       "We can prepare a special arrangement for the day - order 3 days ahead for guaranteed delivery.";
            }

            return $"Hi {first}! Happy early birthday from all of us at Florafern. " +
                   "Order a fresh bouquet 3 days ahead and we will deliver it on the day.";
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Send Reminder";
            Icon = Branding.AppIcon;
            ClientSize = new Size(580, 470);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "Send Reminder",
                Font = FloraTheme.Heading(17F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            var card = new CardPanel
            {
                Location = new Point(24, 62),
                Size = new Size(532, 330)
            };

            card.Controls.Add(new Label
            {
                Text = _occasion.CustomerName,
                Font = FloraTheme.Bold(11F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 16)
            });

            string person = string.IsNullOrWhiteSpace(_occasion.PersonAssociated)
                ? string.Empty
                : $" ({_occasion.PersonAssociated!.Trim()})";

            card.Controls.Add(new Label
            {
                Text = $"{_occasion.OccasionType}{person} {FloraTheme.Bullet} {_occasion.NextDate:MMMM d, yyyy} " +
                       $"({DaysText(_occasion.DaysAway)})",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 40)
            });

            card.Controls.Add(new Label
            {
                Text = "Contact: " + (string.IsNullOrWhiteSpace(_occasion.ContactNumber) ? FloraTheme.Dash : _occasion.ContactNumber),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 60)
            });

            card.Controls.Add(new Label
            {
                Text = "MESSAGE  (you can edit it)",
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 94)
            });

            txtMessage.Multiline = true;
            txtMessage.MaxLength = 500;
            txtMessage.Location = new Point(20, 114);
            txtMessage.Size = new Size(492, 130);
            txtMessage.Text = DefaultMessage();
            card.Controls.Add(txtMessage);

            card.Controls.Add(new Label
            {
                Text =
                    "Copy the message and send it to the customer by SMS or messenger, then click " +
                    "\"Mark as sent\" so the team can see that this reminder was done.",
                ForeColor = FloraTheme.TextMuted,
                Font = FloraTheme.Regular(8.5F),
                AutoSize = false,
                UseMnemonic = false,
                Size = new Size(492, 48),
                Location = new Point(20, 258)
            });

            Controls.Add(card);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 42);
            btnCancel.Location = new Point(24, 412);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnCopy.Text = "Copy message";
            btnCopy.Size = new Size(150, 42);
            btnCopy.Location = new Point(580 - 24 - 170 - 12 - 150, 412);
            FloraTheme.StyleSecondary(btnCopy);
            btnCopy.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(txtMessage.Text);
                    btnCopy.Text = "Copied!";
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    MessageBox.Show(this, "The clipboard is busy. Please try again.", "Copy message");
                }
            };

            btnSend.Text = "Mark as sent";
            btnSend.Size = new Size(170, 42);
            btnSend.Location = new Point(580 - 24 - 170, 412);
            FloraTheme.StylePrimary(btnSend);
            btnSend.Click += BtnSend_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnCopy);
            Controls.Add(btnSend);

            ResumeLayout(false);
            PerformLayout();
        }

        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            string message = txtMessage.Text.Trim();

            if (message.Length == 0)
            {
                MessageBox.Show(this, "Please write a message.", "Send Reminder",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnSend.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.SendReminderAsync(_occasion.CustomerOccasionId, message);

                if (!result.Success)
                {
                    MessageBox.Show(this, result.Message, "Unable to record reminder",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DialogResult = DialogResult.OK;
            }
            finally
            {
                btnSend.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }
}
