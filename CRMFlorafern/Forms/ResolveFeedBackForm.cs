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
    /// Update status / resolve an entry. Owner and Manager only.
    /// Place in: CRMFlorafern.winforms/Forms/ResolveFeedbackForm.cs
    /// </summary>
    public class ResolveFeedbackForm : Form
    {
        private readonly FeedbackService _service;
        private readonly FeedbackListItemDto _item;

        private readonly ChipPicker chipStatus = new(new[] { "Open", "In Progress", "Resolved" }, 460);
        private readonly RoundedTextBox txtResolution = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public ResolveFeedbackForm(FeedbackService service, FeedbackListItemDto item)
        {
            _service = service;
            _item = item;

            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Update Status";
            Icon = Branding.AppIcon;
            ClientSize = new Size(510, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _item.Subject,
                Font = FloraTheme.Bold(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 20)
            });

            Controls.Add(new Label
            {
                Text = $"{_item.Type}  {FloraTheme.Bullet}  {_item.ContactName}  {FloraTheme.Bullet}  " +
                       $"{_item.CreatedAt.ToLocalTime():MMM d, yyyy}",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 44)
            });

            var lblMessage = new Label
            {
                Text = _item.Message,
                Font = FloraTheme.Regular(9F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                UseMnemonic = false,
                Size = new Size(460, 50),
                Location = new Point(24, 68),
                BackColor = FloraTheme.SoftBackground
            };
            Controls.Add(lblMessage);

            Controls.Add(new Label
            {
                Text = "Status",
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 132)
            });

            chipStatus.SelectValue(_item.Status);
            chipStatus.Location = new Point(24, 152);
            chipStatus.SelectionChanged += (_, _) =>
                txtResolution.PlaceholderText = chipStatus.SelectedValue == "Resolved"
                    ? "Required: what was done to resolve this."
                    : "Optional notes.";
            Controls.Add(chipStatus);

            Controls.Add(new Label
            {
                Text = "Resolution Notes",
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 202)
            });

            txtResolution.Multiline = true;
            txtResolution.Location = new Point(24, 222);
            txtResolution.Size = new Size(460, 110);
            txtResolution.MaxLength = 1000;
            txtResolution.Text = _item.Resolution ?? string.Empty;
            txtResolution.PlaceholderText = _item.Status == "Resolved"
                ? "Required: what was done to resolve this."
                : "Optional notes.";
            Controls.Add(txtResolution);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(460, 30);
            lblError.Location = new Point(24, 340);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 368);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save";
            btnSave.Size = new Size(140, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 140, 368);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            string status = chipStatus.SelectedValue;
            string resolution = txtResolution.Text.Trim();

            if (status.Length == 0)
            {
                ShowError("Please choose a status.");
                return;
            }

            if (status == "Resolved" && resolution.Length == 0)
            {
                ShowError("Please add a resolution note before marking this as resolved.");
                return;
            }

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.UpdateStatusAsync(
                    _item.FeedbackId, status, resolution.Length == 0 ? null : resolution);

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
