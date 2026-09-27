using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Super Admin: upgrade, downgrade or renew a shop's plan. Ends the current subscription and starts
    /// a new one; the shop's features change on its next request.
    /// </summary>
    public class ChangePlanForm : Form
    {
        private readonly AdminService _service;
        private readonly int _tenantId;
        private readonly string _shopName;
        private readonly SubscriptionTier _currentTier;

        private readonly ComboBox cmbTier = new();
        private readonly RoundedTextBox txtFee = new();
        private readonly DateTimePicker dtpEnd = new();
        private readonly RoundedTextBox txtNotes = new();
        private readonly Label lblFeatures = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public ChangePlanForm(AdminService service, int tenantId, string shopName, SubscriptionTier currentTier)
        {
            _service = service;
            _tenantId = tenantId;
            _shopName = shopName;
            _currentTier = currentTier;

            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Change Plan";
            Icon = Branding.AppIcon;
            ClientSize = new Size(460, 470);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "Change Plan",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            Controls.Add(new Label
            {
                Text = $"{_shopName}  {FloraTheme.Bullet}  currently on {_currentTier}",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(26, 52)
            });

            Caption("New Plan", 24, 86);
            cmbTier.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTier.FlatStyle = FlatStyle.Flat;
            cmbTier.Font = FloraTheme.Regular(10F);
            cmbTier.Items.AddRange(new object[] { SubscriptionTier.Micro, SubscriptionTier.Small, SubscriptionTier.Enterprise });
            cmbTier.Location = new Point(24, 106);
            cmbTier.Width = 200;
            cmbTier.SelectedIndexChanged += (_, _) => OnTierChanged();
            Controls.Add(cmbTier);

            Caption("Monthly Fee (₱)", 236, 86);
            txtFee.Location = new Point(236, 106);
            txtFee.Width = 200;
            Controls.Add(txtFee);

            lblFeatures.ForeColor = FloraTheme.TextMuted;
            lblFeatures.Font = FloraTheme.Regular(8.5F);
            lblFeatures.AutoSize = false;
            lblFeatures.UseMnemonic = false;   // "Sales & Credit" - otherwise the & is swallowed
            lblFeatures.Size = new Size(412, 46);   // room for three lines of plain-English feature names
            lblFeatures.Location = new Point(24, 142);
            Controls.Add(lblFeatures);

            Caption("Plan Ends", 24, 194);
            dtpEnd.Format = DateTimePickerFormat.Long;
            dtpEnd.ShowCheckBox = true;   // unchecked = no end date
            dtpEnd.Value = DateTime.Today.AddYears(1);
            dtpEnd.Location = new Point(24, 214);
            dtpEnd.Width = 240;   // the long date ("Wednesday, September 27, 2027") plus the checkbox
            Controls.Add(dtpEnd);

            Caption("Notes", 24, 254);
            txtNotes.Location = new Point(24, 274);
            txtNotes.Width = 412;
            txtNotes.Multiline = true;
            txtNotes.Height = 70;
            txtNotes.MaxLength = 300;
            txtNotes.PlaceholderText = "e.g. Paid for 12 months via bank transfer.";
            Controls.Add(txtNotes);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(412, 34);
            lblError.Location = new Point(24, 356);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 410);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Size = new Size(150, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 410);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            cmbTier.SelectedItem = _currentTier;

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

        private void OnTierChanged()
        {
            if (cmbTier.SelectedItem is not SubscriptionTier tier)
                return;

            txtFee.Text = TierFeatures.DefaultMonthlyFee(tier).ToString("0.##", CultureInfo.InvariantCulture);
            lblFeatures.Text = "Includes: " + string.Join(", ", TierFeatures.For(tier).Select(MySubscriptionForm.FeatureLabel));

            btnSave.Text = tier == _currentTier ? "Renew Plan"
                : tier > _currentTier ? "Upgrade"
                : "Downgrade";
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            if (cmbTier.SelectedItem is not SubscriptionTier tier)
                return;

            if (!decimal.TryParse(txtFee.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal fee) || fee < 0)
            {
                ShowError("Please enter a valid monthly fee.");
                return;
            }

            if (tier < _currentTier)
            {
                var confirm = MessageBox.Show(this,
                    $"Downgrade {_shopName} to {tier}?\n\nFeatures that {tier} does not include will be locked for its staff straight away. " +
                    "Its data is kept.",
                    "Downgrade plan", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                if (confirm != DialogResult.Yes)
                    return;
            }

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.ChangePlanAsync(_tenantId, new ChangePlanRequest
                {
                    Tier = tier,
                    MonthlyFee = fee,
                    EndDate = dtpEnd.Checked ? dtpEnd.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime() : null,
                    Notes = txtNotes.Text.Trim()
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
