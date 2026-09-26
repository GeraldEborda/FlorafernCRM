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
    /// Log a new Inquiry, Complaint, or Feedback entry.
    /// Place in: CRMFlorafern.winforms/Forms/NewFeedbackForm.cs
    /// </summary>
    public class NewFeedbackForm : Form
    {
        private readonly FeedbackService _service;

        private readonly ChipPicker chipType = new(new[] { "Inquiry", "Complaint", "Feedback" }, 512);
        private readonly RoundedTextBox txtContactName = new();
        private readonly RoundedTextBox txtContactNumber = new();
        private readonly RoundedTextBox txtSubject = new();
        private readonly RoundedTextBox txtMessage = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public NewFeedbackForm(FeedbackService service)
        {
            _service = service;
            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Log Inquiry / Complaint / Feedback";
            Icon = Branding.AppIcon;
            ClientSize = new Size(560, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "New Entry",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            AddLabel("Type", 24, 56);
            chipType.SelectValue("Inquiry");
            chipType.Location = new Point(24, 76);
            Controls.Add(chipType);

            AddLabel("Contact Name *", 24, 118);
            txtContactName.Location = new Point(24, 138);
            txtContactName.Width = 246;
            txtContactName.PlaceholderText = "Customer or caller's name";
            txtContactName.MaxLength = 150;
            Controls.Add(txtContactName);

            AddLabel("Contact Number", 290, 118);
            txtContactNumber.Location = new Point(290, 138);
            txtContactNumber.Width = 246;
            txtContactNumber.PlaceholderText = "Optional";
            txtContactNumber.MaxLength = 30;
            Controls.Add(txtContactNumber);

            AddLabel("Subject *", 24, 186);
            txtSubject.Location = new Point(24, 206);
            txtSubject.Width = 512;
            txtSubject.PlaceholderText = "Short summary";
            txtSubject.MaxLength = 150;
            Controls.Add(txtSubject);

            AddLabel("Message *", 24, 254);
            txtMessage.Multiline = true;
            txtMessage.Location = new Point(24, 274);
            txtMessage.Size = new Size(512, 150);
            txtMessage.MaxLength = 1000;
            txtMessage.PlaceholderText = "Details of the inquiry, complaint, or feedback.";
            Controls.Add(txtMessage);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(512, 36);
            lblError.Location = new Point(24, 432);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 42);
            btnCancel.Location = new Point(24, 494);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save Entry";
            btnSave.Size = new Size(150, 42);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 494);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private void AddLabel(string text, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            string type = chipType.SelectedValue;
            string contactName = txtContactName.Text.Trim();
            string subject = txtSubject.Text.Trim();
            string message = txtMessage.Text.Trim();

            if (type.Length == 0)
            {
                ShowError("Please choose a type.");
                return;
            }

            if (contactName.Length == 0)
            {
                ShowError("Contact name is required.");
                return;
            }

            if (subject.Length == 0)
            {
                ShowError("Subject is required.");
                return;
            }

            if (message.Length == 0)
            {
                ShowError("Message is required.");
                return;
            }

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.CreateAsync(new CreateFeedbackRequest
                {
                    Type = type,
                    ContactName = contactName,
                    ContactNumber = txtContactNumber.Text.Trim(),
                    Subject = subject,
                    Message = message
                });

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
