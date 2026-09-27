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
    /// Super Admin: add a shop (details, first plan and the Owner's sign-in) or edit a shop's details.
    /// Plans of existing shops are changed with ChangePlanForm.
    /// </summary>
    public class ShopEditForm : Form
    {
        private const int Left1 = 24, Left2 = 262, FieldW = 214;

        private readonly AdminService _service;
        private readonly TenantListItemDto? _existing;

        private readonly RoundedTextBox txtName = new();
        private readonly RoundedTextBox txtSlug = new();
        private readonly RoundedTextBox txtEmail = new();
        private readonly RoundedTextBox txtPhone = new();
        private readonly RoundedTextBox txtAddress = new();

        private readonly ComboBox cmbTier = new();
        private readonly RoundedTextBox txtFee = new();
        private readonly DateTimePicker dtpEnd = new();

        private readonly RoundedTextBox txtOwnerFirst = new();
        private readonly RoundedTextBox txtOwnerLast = new();
        private readonly RoundedTextBox txtOwnerUser = new();
        private readonly RoundedTextBox txtOwnerPassword = new();

        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        private bool IsNew => _existing == null;

        public ShopEditForm(AdminService service, TenantListItemDto? existing = null)
        {
            _service = service;
            _existing = existing;

            BuildUi();

            if (existing != null)
            {
                txtName.Text = existing.Name;
                txtSlug.Text = existing.Slug;
                txtEmail.Text = existing.ContactEmail;
                txtPhone.Text = existing.ContactNumber;
                txtAddress.Text = existing.Address;
            }
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = IsNew ? "New Shop" : "Edit Shop";
            Icon = Branding.AppIcon;
            ClientSize = new Size(500, IsNew ? 640 : 380);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Heading(IsNew ? "New Shop" : $"Edit {_existing!.Name}", 18, 15F);

            int y = 60;
            Field("Shop Name", txtName, Left1, y, FieldW);
            Field("Shop Code", txtSlug, Left2, y, FieldW);
            txtName.MaxLength = 150;
            txtSlug.MaxLength = 60;
            txtSlug.PlaceholderText = "e.g. bloom-davao";
            txtSlug.Enabled = IsNew;   // the code identifies the shop and cannot change

            y += 64;
            Field("Contact Email", txtEmail, Left1, y, FieldW);
            Field("Contact Number", txtPhone, Left2, y, FieldW);

            y += 64;
            Field("Address", txtAddress, Left1, y, Left2 + FieldW - Left1);
            txtAddress.MaxLength = 300;

            if (IsNew)
            {
                y += 70;
                Heading("First Plan", y, 11F);

                y += 30;
                Caption("Plan", Left1, y);
                cmbTier.DropDownStyle = ComboBoxStyle.DropDownList;
                cmbTier.FlatStyle = FlatStyle.Flat;
                cmbTier.Font = FloraTheme.Regular(10F);
                cmbTier.Items.AddRange(new object[] { SubscriptionTier.Micro, SubscriptionTier.Small, SubscriptionTier.Enterprise });
                cmbTier.Location = new Point(Left1, y + 20);
                cmbTier.Width = FieldW;
                cmbTier.SelectedIndexChanged += (_, _) =>
                {
                    if (cmbTier.SelectedItem is SubscriptionTier t)
                        txtFee.Text = TierFeatures.DefaultMonthlyFee(t).ToString("0.##", CultureInfo.InvariantCulture);
                };
                Controls.Add(cmbTier);

                Field("Monthly Fee (₱)", txtFee, Left2, y, FieldW);
                cmbTier.SelectedIndex = 0;

                y += 64;
                Caption("Plan Ends", Left1, y);
                dtpEnd.Format = DateTimePickerFormat.Long;
                dtpEnd.ShowCheckBox = true;   // unchecked = no end date
                dtpEnd.Value = DateTime.Today.AddYears(1);
                dtpEnd.Location = new Point(Left1, y + 20);
                dtpEnd.Width = FieldW;
                Controls.Add(dtpEnd);

                y += 70;
                Heading("Owner Account", y, 11F);

                y += 30;
                Field("First Name", txtOwnerFirst, Left1, y, FieldW);
                Field("Last Name", txtOwnerLast, Left2, y, FieldW);

                y += 64;
                Field("Username", txtOwnerUser, Left1, y, FieldW);
                Field("Password (8+ characters)", txtOwnerPassword, Left2, y, FieldW);
                txtOwnerPassword.UseSystemPasswordChar = true;
            }

            // The error line sits below the last row of fields and the dialog grows to fit, so a message can
            // never cover the Username / Password boxes.
            y += 70;
            ClientSize = new Size(ClientSize.Width, y + 34 + 12 + 56);
            int bottom = ClientSize.Height;

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(452, 34);
            lblError.Location = new Point(Left1, y);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(Left1, bottom - 56);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = IsNew ? "Create Shop" : "Save Changes";
            btnSave.Size = new Size(150, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, bottom - 56);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private void Heading(string text, int y, float size) =>
            Controls.Add(new Label
            {
                Text = text,
                Font = FloraTheme.Heading(size),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(Left1, y)
            });

        private void Caption(string text, int x, int y) =>
            Controls.Add(new Label
            {
                Text = text,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });

        private void Field(string label, RoundedTextBox box, int x, int y, int width)
        {
            Caption(label, x, y);
            box.Location = new Point(x, y + 20);
            box.Width = width;
            Controls.Add(box);
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            if (txtName.Text.Trim().Length == 0)
            {
                ShowError("Shop name is required.");
                return;
            }

            ApiResult result;

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                if (IsNew)
                {
                    if (!decimal.TryParse(txtFee.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal fee) || fee < 0)
                    {
                        ShowError("Please enter a valid monthly fee.");
                        return;
                    }

                    result = await _service.CreateShopAsync(new CreateTenantRequest
                    {
                        Name = txtName.Text.Trim(),
                        Slug = txtSlug.Text.Trim(),
                        Tier = (SubscriptionTier)cmbTier.SelectedItem!,
                        ContactEmail = txtEmail.Text.Trim(),
                        ContactNumber = txtPhone.Text.Trim(),
                        Address = txtAddress.Text.Trim(),
                        MonthlyFee = fee,
                        SubscriptionEndDate = dtpEnd.Checked ? dtpEnd.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime() : null,
                        OwnerFirstName = txtOwnerFirst.Text.Trim(),
                        OwnerLastName = txtOwnerLast.Text.Trim(),
                        OwnerUsername = txtOwnerUser.Text.Trim(),
                        OwnerPassword = txtOwnerPassword.Text
                    });
                }
                else
                {
                    result = await _service.UpdateShopAsync(_existing!.TenantId, new UpdateTenantRequest
                    {
                        Name = txtName.Text.Trim(),
                        ContactEmail = txtEmail.Text.Trim(),
                        ContactNumber = txtPhone.Text.Trim(),
                        Address = txtAddress.Text.Trim()
                    });
                }

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                if (IsNew)
                {
                    MessageBox.Show(this,
                        $"{txtName.Text.Trim()} was created.\n\nThe owner can now sign in as \"{txtOwnerUser.Text.Trim()}\" " +
                        "with the password you set.",
                        "Shop created", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
