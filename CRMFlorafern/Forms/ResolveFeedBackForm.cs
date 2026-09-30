using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Feedback;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Update status / resolve an entry (Owner and Manager only), or view a closed one.
    /// Inquiries and complaints: Open, In Progress, Resolved (a note is required to resolve).
    /// Feedback: Open or Acknowledged, with an optional reply (FeedbackStatus).
    /// Resolved and acknowledged entries open read-only.
    /// </summary>
    public class ResolveFeedbackForm : Form
    {
        private readonly FeedbackService _service;
        private readonly FeedbackListItemDto _item;
        private readonly bool _isFeedback;
        private readonly bool _readOnly;

        private readonly ChipPicker chipStatus;
        private readonly RoundedTextBox txtResolution = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public ResolveFeedbackForm(FeedbackService service, FeedbackListItemDto item)
        {
            _service = service;
            _item = item;
            _isFeedback = FeedbackStatus.IsFeedback(item.Type);
            _readOnly = item.Status == FeedbackStatus.Resolved;

            // A closed entry shows only its final status.
            chipStatus = new ChipPicker(
                _readOnly ? new[] { FeedbackStatus.Display(item.Type, item.Status) } : FeedbackStatus.ChoicesFor(item.Type),
                460)
            {
                SingleSelect = true
            };

            BuildUi();
        }

        private string NoteLabel => _isFeedback ? (_readOnly ? "Reply" : "Reply (optional)") : "Resolution Notes";

        private string Placeholder(string status) =>
            _isFeedback
                ? "Optional: your reply or thank-you to the customer."
                : status == FeedbackStatus.Resolved
                    ? "Required: what was done to resolve this."
                    : "Optional notes.";

        private void BuildUi()
        {
            SuspendLayout();

            Text = _readOnly ? "View Entry" : "Update Status";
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

            // An In Progress feedback entry (from before Acknowledged) has no matching chip: nothing is
            // preselected, so the user picks Open or Acknowledged.
            chipStatus.SelectValue(FeedbackStatus.Display(_item.Type, _item.Status));
            chipStatus.Location = new Point(24, 152);
            chipStatus.Enabled = !_readOnly;
            chipStatus.SelectionChanged += (_, _) =>
                txtResolution.PlaceholderText = Placeholder(FeedbackStatus.ToStored(chipStatus.SelectedValue) ?? string.Empty);
            Controls.Add(chipStatus);

            Controls.Add(new Label
            {
                Text = NoteLabel,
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
            txtResolution.ReadOnly = _readOnly;
            txtResolution.PlaceholderText = _readOnly
                ? (_isFeedback ? "No reply was added." : string.Empty)
                : Placeholder(_item.Status);
            Controls.Add(txtResolution);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(460, 30);
            lblError.Location = new Point(24, 340);
            lblError.Visible = false;
            Controls.Add(lblError);

            if (_readOnly)
            {
                // Who closed it, and when.
                string by = string.IsNullOrWhiteSpace(_item.ResolvedByName) ? string.Empty : $" by {_item.ResolvedByName}";
                string when = _item.ResolvedAt is DateTime at ? $" on {at.ToLocalTime():MMM d, yyyy}" : string.Empty;

                lblError.ForeColor = FloraTheme.TextMuted;
                lblError.Text = $"{FeedbackStatus.Display(_item.Type, _item.Status)}{by}{when}.";
                lblError.Visible = true;
            }

            btnCancel.Text = _readOnly ? "Close" : "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 368);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;
            Controls.Add(btnCancel);

            if (_readOnly)
            {
                // Keep the caret out of the read-only note, so its placeholder ("No reply was added.") shows.
                ActiveControl = btnCancel;
            }
            else
            {
                btnSave.Text = "Save";
                btnSave.Size = new Size(140, 40);
                btnSave.Location = new Point(ClientSize.Width - 24 - 140, 368);
                FloraTheme.StylePrimary(btnSave);
                btnSave.Click += BtnSave_Click;
                Controls.Add(btnSave);
            }

            ResumeLayout(false);
            PerformLayout();
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            // Acknowledged is stored as Resolved.
            string? status = FeedbackStatus.ToStored(chipStatus.SelectedValue);
            string resolution = txtResolution.Text.Trim();

            if (status == null)
            {
                ShowError("Please choose a status.");
                return;
            }

            if (status == FeedbackStatus.Resolved && resolution.Length == 0 && FeedbackStatus.NoteRequired(_item.Type))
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

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                DialogResult = DialogResult.OK;
            }
            finally
            {
                if (!this.IsGone())
                {
                    btnSave.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private void ShowError(string message)
        {
            lblError.ForeColor = FloraTheme.Danger;
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
