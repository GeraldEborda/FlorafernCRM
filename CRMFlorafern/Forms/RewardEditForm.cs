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
    /// Add / Edit a loyalty reward.
    /// Place in: CRMFlorafern.winforms/Forms/RewardEditForm.cs
    /// </summary>
    public class RewardEditForm : Form
    {
        private readonly LoyaltyService _service;
        private readonly LoyaltyRewardDto? _existing;

        private readonly RoundedTextBox txtName = new();
        private readonly RoundedTextBox txtPoints = new();
        private readonly RoundedTextBox txtDescription = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public RewardEditForm(LoyaltyService service, LoyaltyRewardDto? existing = null)
        {
            _service = service;
            _existing = existing;

            BuildUi();

            if (existing != null)
            {
                txtName.Text = existing.Name;
                txtPoints.Text = existing.PointsRequired.ToString();
                txtDescription.Text = existing.Description;
            }
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = _existing == null ? "Add Reward" : "Edit Reward";
            Icon = Branding.AppIcon;
            ClientSize = new Size(460, 380);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _existing == null ? "New Reward" : "Edit Reward",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            AddField("Reward Name", txtName, 60);
            txtName.PlaceholderText = "e.g. Free Bud Vase";
            txtName.MaxLength = 150;

            AddField("Points Required", txtPoints, 128);
            txtPoints.PlaceholderText = "e.g. 100";
            txtPoints.MaxLength = 6;

            AddField("Description", txtDescription, 196);
            txtDescription.Multiline = true;
            txtDescription.Height = 90;
            txtDescription.PlaceholderText = "What the customer gets.";
            txtDescription.MaxLength = 400;

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(412, 34);
            lblError.Location = new Point(24, 296);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 330);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save Reward";
            btnSave.Size = new Size(150, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 330);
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
            box.Width = 412;
            Controls.Add(box);
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            string name = txtName.Text.Trim();

            if (name.Length == 0)
            {
                ShowError("Reward name is required.");
                return;
            }

            if (!int.TryParse(txtPoints.Text.Trim(), out int points) || points < 1)
            {
                ShowError("Please enter a valid number of points (1 or more).");
                return;
            }

            var request = new SaveRewardRequest
            {
                Name = name,
                PointsRequired = points,
                Description = txtDescription.Text.Trim()
            };

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = _existing == null
                    ? await _service.CreateRewardAsync(request)
                    : await _service.UpdateRewardAsync(_existing.LoyaltyRewardId, request);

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
