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
    /// <summary>
    /// Owner: add a Manager/Florist account, or edit a staff member's details, role and branch.
    /// Manager: the same for Florists only (floristOnly), at their own branch when they have one (lockedBranchId).
    /// </summary>
    public class UserEditForm : Form
    {
        private const int Left1 = 24, Left2 = 262, FieldW = 214;

        private readonly UserService _service;
        private readonly StaffUserDto? _existing;
        private readonly bool _showBranch;
        private readonly bool _floristOnly;

        private readonly RoundedTextBox txtFirst = new();
        private readonly RoundedTextBox txtLast = new();
        private readonly RoundedTextBox txtUsername = new();
        private readonly RoundedTextBox txtPassword = new();
        private readonly RoundedTextBox txtEmail = new();
        private readonly RoundedTextBox txtContact = new();
        private readonly ComboBox cmbRole = new();
        private readonly ComboBox cmbBranch = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        private bool IsNew => _existing == null;
        private bool IsOwnerAccount => _existing?.Role == "Owner";

        public UserEditForm(UserService service, StaffUserDto? existing, List<BranchDto> activeBranches, bool showBranch,
            bool floristOnly = false, int? lockedBranchId = null)
        {
            _service = service;
            _existing = existing;
            _showBranch = showBranch && !IsOwnerAccount;
            _floristOnly = floristOnly;

            BuildUi();

            // Id 0 stands for "All branches".
            cmbBranch.Items.Add(new BranchDto { BranchId = 0, Name = "All branches" });
            foreach (var b in activeBranches)
                cmbBranch.Items.Add(b);

            cmbRole.Items.AddRange(floristOnly ? new object[] { "Florist" } : new object[] { "Florist", "Manager" });
            cmbRole.SelectedIndex = 0;

            if (existing != null)
            {
                txtFirst.Text = existing.FirstName;
                txtLast.Text = existing.LastName;
                txtUsername.Text = existing.Username;
                txtEmail.Text = existing.Email;
                txtContact.Text = existing.ContactNumber;

                if (IsOwnerAccount)
                    cmbRole.Items.Add("Owner");

                cmbRole.SelectedItem = existing.Role;
            }

            cmbBranch.SelectedIndex = Math.Max(0, cmbBranch.Items.Cast<BranchDto>()
                .ToList()
                .FindIndex(b => b.BranchId == (lockedBranchId ?? existing?.BranchId ?? 0)));

            if (lockedBranchId != null)
                cmbBranch.Enabled = false;
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = IsNew ? "New Staff Account" : "Edit Staff Account";
            Icon = Branding.AppIcon;
            ClientSize = new Size(500, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = IsNew ? "New Staff Account" : $"Edit {_existing!.FullName}",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(Left1, 18)
            });

            int y = 60;
            Field("First Name", txtFirst, Left1, y);
            Field("Last Name", txtLast, Left2, y);
            txtFirst.MaxLength = txtLast.MaxLength = 100;

            y += 64;
            Field("Username", txtUsername, Left1, y);
            txtUsername.MaxLength = 100;
            txtUsername.Enabled = IsNew;   // usernames do not change

            if (IsNew)
            {
                Field("Password (8+ characters)", txtPassword, Left2, y);
                txtPassword.UseSystemPasswordChar = true;
            }

            y += 64;
            Field("Email", txtEmail, Left1, y);
            Field("Contact Number", txtContact, Left2, y);
            txtEmail.MaxLength = 200;
            txtContact.MaxLength = 30;

            y += 64;
            Caption("Role", Left1, y);
            StyleCombo(cmbRole, Left1, y + 20);
            cmbRole.Enabled = !IsOwnerAccount && !_floristOnly;

            if (_showBranch)
            {
                Caption("Works At", Left2, y);
                StyleCombo(cmbBranch, Left2, y + 20);
            }

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(452, 34);
            lblError.Location = new Point(Left1, 326);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(Left1, 364);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = IsNew ? "Create Account" : "Save Changes";
            btnSave.Size = new Size(150, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 364);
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

        private void Field(string label, RoundedTextBox box, int x, int y)
        {
            Caption(label, x, y);
            box.Location = new Point(x, y + 20);
            box.Width = FieldW;
            Controls.Add(box);
        }

        private void StyleCombo(ComboBox combo, int x, int y)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            combo.Font = FloraTheme.Regular(10F);
            combo.DisplayMember = nameof(BranchDto.Name);
            combo.Location = new Point(x, y);
            combo.Width = FieldW;
            Controls.Add(combo);
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            int? branchId = _showBranch && cmbBranch.SelectedItem is BranchDto b && b.BranchId != 0 ? b.BranchId : null;
            string role = cmbRole.SelectedItem?.ToString() ?? "Florist";

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                ApiResult result = IsNew
                    ? await _service.CreateAsync(new CreateStaffRequest
                    {
                        FirstName = txtFirst.Text.Trim(),
                        LastName = txtLast.Text.Trim(),
                        Username = txtUsername.Text.Trim(),
                        Password = txtPassword.Text,
                        Email = txtEmail.Text.Trim(),
                        ContactNumber = txtContact.Text.Trim(),
                        Role = role,
                        BranchId = branchId
                    })
                    : await _service.UpdateAsync(_existing!.UserId, new UpdateStaffRequest
                    {
                        FirstName = txtFirst.Text.Trim(),
                        LastName = txtLast.Text.Trim(),
                        Email = txtEmail.Text.Trim(),
                        ContactNumber = txtContact.Text.Trim(),
                        Role = role,
                        BranchId = branchId
                    });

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
