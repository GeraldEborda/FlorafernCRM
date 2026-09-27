using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>Add / Edit a branch (Owner, Enterprise plan).</summary>
    public class BranchEditForm : Form
    {
        private readonly BranchService _service;
        private readonly BranchDto? _existing;

        private readonly RoundedTextBox txtName = new();
        private readonly RoundedTextBox txtAddress = new();
        private readonly RoundedTextBox txtContact = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public BranchEditForm(BranchService service, BranchDto? existing = null)
        {
            _service = service;
            _existing = existing;

            BuildUi();

            if (existing != null)
            {
                txtName.Text = existing.Name;
                txtAddress.Text = existing.Address;
                txtContact.Text = existing.ContactNumber;
            }
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = _existing == null ? "Add Branch" : "Edit Branch";
            Icon = Branding.AppIcon;
            ClientSize = new Size(460, 340);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _existing == null ? "New Branch" : "Edit Branch",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            AddField("Branch Name", txtName, 60);
            txtName.PlaceholderText = "e.g. Lanang Branch";
            txtName.MaxLength = 100;

            AddField("Address", txtAddress, 128);
            txtAddress.PlaceholderText = "Street, barangay, city";
            txtAddress.MaxLength = 300;

            AddField("Contact Number", txtContact, 196);
            txtContact.PlaceholderText = "e.g. 09171234567";
            txtContact.MaxLength = 30;

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(412, 34);
            lblError.Location = new Point(24, 256);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 290);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save Branch";
            btnSave.Size = new Size(150, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 290);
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
                ShowError("Branch name is required.");
                return;
            }

            var request = new SaveBranchRequest
            {
                Name = name,
                Address = txtAddress.Text.Trim(),
                ContactNumber = txtContact.Text.Trim()
            };

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = _existing == null
                    ? await _service.CreateAsync(request)
                    : await _service.UpdateAsync(_existing.BranchId, request);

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
