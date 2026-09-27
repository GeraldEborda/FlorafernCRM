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
    /// <summary>Moves a staff member to one branch, or lets them work across all branches (Owner).</summary>
    public class AssignBranchForm : Form
    {
        private readonly BranchService _service;
        private readonly StaffBranchDto _staff;

        private readonly ComboBox cmbBranch = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public AssignBranchForm(BranchService service, StaffBranchDto staff, List<BranchDto> activeBranches)
        {
            _service = service;
            _staff = staff;

            BuildUi();

            // Id 0 stands for "All branches" (no fixed branch).
            cmbBranch.Items.Add(new BranchDto { BranchId = 0, Name = "All branches" });
            foreach (var b in activeBranches)
                cmbBranch.Items.Add(b);

            cmbBranch.SelectedIndex = Math.Max(0, cmbBranch.Items.Cast<BranchDto>()
                .ToList()
                .FindIndex(b => b.BranchId == (staff.BranchId ?? 0)));
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Change Branch";
            Icon = Branding.AppIcon;
            ClientSize = new Size(420, 250);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "Change Branch",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            Controls.Add(new Label
            {
                Text = $"{_staff.FullName} ({_staff.Role})",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(26, 52)
            });

            Controls.Add(new Label
            {
                Text = "Works at",
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 88)
            });

            cmbBranch.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbBranch.FlatStyle = FlatStyle.Flat;
            cmbBranch.BackColor = Color.White;
            cmbBranch.Font = FloraTheme.Regular(10F);
            cmbBranch.DisplayMember = nameof(BranchDto.Name);
            cmbBranch.Location = new Point(24, 108);
            cmbBranch.Width = 372;
            Controls.Add(cmbBranch);

            Controls.Add(new Label
            {
                Text = "Staff at one branch only see that branch's sales and reports.",
                ForeColor = FloraTheme.TextMuted,
                Font = FloraTheme.Regular(8F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 140)
            });

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(372, 30);
            lblError.Location = new Point(24, 162);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 196);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save";
            btnSave.Size = new Size(120, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 120, 196);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            if (cmbBranch.SelectedItem is not BranchDto branch)
                return;

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.AssignStaffAsync(_staff.UserId, branch.BranchId == 0 ? null : branch.BranchId);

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
