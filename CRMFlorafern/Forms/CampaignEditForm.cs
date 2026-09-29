using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>Create or edit a draft campaign: name, channel, audience and message.</summary>
    public class CampaignEditForm : Form
    {
        private static readonly string[] Channels = { "SMS", "Email", "Facebook" };

        private readonly CampaignService _service;
        private readonly List<CampaignAudienceDto> _audiences;
        private readonly CampaignDto? _existing;

        private readonly RoundedTextBox txtName = new();
        private readonly ComboBox cmbChannel = new();
        private readonly ComboBox cmbAudience = new();
        private readonly Label lblAudienceInfo = new();
        private readonly RoundedTextBox txtMessage = new();
        private readonly Label lblCount = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        /// <param name="presetAudience">For a new campaign: the audience to start with (e.g. a segment clicked in BI).</param>
        public CampaignEditForm(CampaignService service, List<CampaignAudienceDto> audiences, CampaignDto? existing = null,
            string? presetAudience = null)
        {
            _service = service;
            _audiences = audiences;
            _existing = existing;

            BuildUi();

            cmbChannel.Items.AddRange(Channels);
            cmbAudience.DisplayMember = nameof(CampaignAudienceDto.Label);
            foreach (var a in audiences)
                cmbAudience.Items.Add(a);

            txtName.Text = existing?.Name ?? string.Empty;
            txtMessage.Text = existing?.Message ?? "Hi {FirstName}! ";
            cmbChannel.SelectedItem = existing?.Channel ?? "SMS";
            string? audienceKey = existing?.Audience ?? presetAudience;
            cmbAudience.SelectedItem = audiences.FirstOrDefault(a => a.Key == audienceKey) ?? audiences.FirstOrDefault();

            UpdateInfo();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = _existing == null ? "New Campaign" : "Edit Campaign";
            Icon = Branding.AppIcon;
            ClientSize = new Size(520, 520);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _existing == null ? "New Campaign" : "Edit Campaign",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            Caption("Campaign Name", 24, 60);
            txtName.Location = new Point(24, 80);
            txtName.Width = 472;
            txtName.MaxLength = 150;
            txtName.PlaceholderText = "e.g. Valentine's Early Bird";
            Controls.Add(txtName);

            Caption("Channel", 24, 126);
            StyleCombo(cmbChannel, 24, 146, 140);
            cmbChannel.SelectedIndexChanged += (_, _) => UpdateInfo();

            Caption("Audience", 180, 126);
            StyleCombo(cmbAudience, 180, 146, 316);
            cmbAudience.SelectedIndexChanged += (_, _) => UpdateInfo();

            lblAudienceInfo.ForeColor = FloraTheme.TextMuted;
            lblAudienceInfo.Font = FloraTheme.Regular(8.5F);
            lblAudienceInfo.AutoSize = false;
            lblAudienceInfo.Size = new Size(472, 36);
            lblAudienceInfo.Location = new Point(24, 180);
            Controls.Add(lblAudienceInfo);

            Caption("Message", 24, 222);
            txtMessage.Location = new Point(24, 242);
            txtMessage.Width = 472;
            txtMessage.Multiline = true;
            txtMessage.Height = 150;
            txtMessage.MaxLength = 1000;
            txtMessage.TextChanged += (_, _) => UpdateCount();
            Controls.Add(txtMessage);

            lblCount.ForeColor = FloraTheme.TextMuted;
            lblCount.Font = FloraTheme.Regular(8F);
            lblCount.AutoSize = false;
            lblCount.Size = new Size(472, 18);
            lblCount.Location = new Point(24, 396);
            Controls.Add(lblCount);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(472, 34);
            lblError.Location = new Point(24, 420);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 462);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save Draft";
            btnSave.Size = new Size(140, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 140, 462);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private void Caption(string text, int x, int y) =>
            Controls.Add(new Label
            {
                Text = text,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });

        private void StyleCombo(ComboBox combo, int x, int y, int width)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            combo.Font = FloraTheme.Regular(10F);
            combo.Location = new Point(x, y);
            combo.Width = width;
            Controls.Add(combo);
        }

        /// <summary>Shows who the audience is and how many consenting customers the channel reaches.</summary>
        private void UpdateInfo()
        {
            if (cmbAudience.SelectedItem is not CampaignAudienceDto a)
                return;

            string channel = cmbChannel.SelectedItem?.ToString() ?? "SMS";
            int count = channel switch
            {
                "Email" => a.EmailCount,
                "Facebook" => a.FacebookCount,
                _ => a.SmsCount
            };

            string reach = channel switch
            {
                "Email" => "with an email address",
                "SMS" => "with a mobile number",
                _ => string.Empty
            };

            lblAudienceInfo.Text = $"{a.Description}\r\nReaches {count:N0} consenting customer{(count == 1 ? "" : "s")} {reach}".TrimEnd() + ".";
            lblAudienceInfo.ForeColor = count == 0 ? FloraTheme.Warning : FloraTheme.TextMuted;
        }

        private void UpdateCount()
        {
            int length = txtMessage.Text.Length;
            string sms = cmbChannel.SelectedItem?.ToString() == "SMS" && length > 160 ? "  (longer than one SMS)" : string.Empty;
            lblCount.Text = $"{length} / 1000 characters. {{FirstName}} = customer's first name, {{ShopName}} = your shop's name.{sms}";
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            if (cmbAudience.SelectedItem is not CampaignAudienceDto audience)
                return;

            var request = new SaveCampaignRequest
            {
                Name = txtName.Text.Trim(),
                Message = txtMessage.Text.Trim(),
                Channel = cmbChannel.SelectedItem?.ToString() ?? "SMS",
                Audience = audience.Key
            };

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = _existing == null
                    ? await _service.CreateAsync(request)
                    : await _service.UpdateAsync(_existing.CampaignId, request);

                if (!result.Success)
                {
                    lblError.Text = result.Message;
                    lblError.Visible = true;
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
    }
}
