using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Users (staff management). Owner: add Manager/Florist accounts, edit them, set their branch
    /// (Enterprise), (de)activate them and reset passwords. Manager: the same for Florist accounts
    /// only; Manager and Owner rows are view only. A Manager assigned to a branch works at that branch.
    /// </summary>
    public class UsersForm : Form
    {
        private readonly UserService _service;
        private readonly BranchService _branches;
        private readonly SessionContext _session;

        private readonly DataGridView grid;
        private readonly RoundedButton btnEdit = PageKit.Button("Edit", 90);
        private readonly RoundedButton btnToggle = PageKit.Button("Deactivate", 120);
        private readonly RoundedButton btnPassword = PageKit.Button("Reset Password", 150);

        public UsersForm(ApiClient api, SessionContext session)
        {
            _service = new UserService(api);
            _branches = new BranchService(api);
            _session = session;

            grid = _session.Has(Feature.Branching)
                ? PageKit.Grid(("NAME", 20), ("USERNAME", 14), ("ROLE", 10), ("BRANCH", 14), ("CONTACT", 14), ("LAST SIGN-IN", 18), ("STATUS", 10))
                : PageKit.Grid(("NAME", 23), ("USERNAME", 17), ("ROLE", 12), ("CONTACT", 16), ("LAST SIGN-IN", 20), ("STATUS", 12));

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private bool CanManage => _session.IsOwner || _session.IsManager;

        /// <summary>The Owner manages every row; a Manager only Florists, and one assigned to a branch only at that branch.</summary>
        private bool CanManageRow(StaffUserDto u) =>
            _session.IsOwner ||
            (_session.IsManager && u.Role == "Florist" && (!_session.IsBranchRestricted || u.BranchId == _session.BranchId));

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Users");

            var btnNew = PageKit.Button("New Staff", 140, primary: true, icon: IconKind.UserPlus);
            btnNew.Visible = CanManage;
            btnNew.Click += async (_, _) => await EditAsync(null);

            btnEdit.Click += async (_, _) => { if (Selected() is StaffUserDto u && CanManageRow(u)) await EditAsync(u); };
            btnToggle.Click += async (_, _) => await ToggleAsync();
            btnPassword.Click += async (_, _) => await ResetPasswordAsync();

            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += (_, _) => UpdateButtons();
            grid.CellDoubleClick += async (_, e) =>
            {
                if (CanManage && e.RowIndex >= 0 && Selected() is StaffUserDto u && CanManageRow(u))
                    await EditAsync(u);
            };

            var buttons = CanManage ? new Control[] { btnEdit, btnToggle, btnPassword } : Array.Empty<Control>();

            Controls.Add(PageKit.Card("STAFF ACCOUNTS", grid, buttons));
            Controls.Add(PageKit.Header("Users",
                CanManage ? "Your shop's staff accounts: who can sign in, and what they can do" : "Your shop's staff accounts",
                btnNew));

            ResumeLayout(false);
            PerformLayout();
        }

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetAllAsync();

                if (this.IsGone())
                    return;

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(this, result.Message, "Unable to load staff",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                Fill(result.Data);
            }
            finally
            {
                if (!this.IsGone())
                {
                    Cursor = Cursors.Default;
                    UpdateButtons();
                }
            }
        }

        private void Fill(List<StaffUserDto> users)
        {
            int? keep = Selected()?.UserId;
            bool branches = _session.Has(Feature.Branching);

            grid.Rows.Clear();

            foreach (var u in users)
            {
                var cells = new List<object>
                {
                    u.UserId == _session.UserId ? $"{u.FullName}  (you)" : u.FullName,
                    u.Username,
                    u.Role
                };

                if (branches)
                    cells.Add(u.BranchName);

                cells.Add(string.IsNullOrWhiteSpace(u.ContactNumber) ? FloraTheme.Dash : u.ContactNumber);
                cells.Add(u.LastLoginAt?.ToLocalTime().ToString("MMM d, yyyy h:mm tt") ?? "Never");
                cells.Add(u.IsActive ? "Active" : "Inactive");

                int i = grid.Rows.Add(cells.ToArray());
                grid.Rows[i].Tag = u;
                grid.Rows[i].Selected = u.UserId == keep;
            }

            if (keep == null)
                grid.ClearSelection();
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not StaffUserDto u)
                return;

            if (e.ColumnIndex == 0)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == grid.Columns.Count - 1)
                e.CellStyle.ForeColor = u.IsActive ? FloraTheme.Success : FloraTheme.TextMuted;
            else if (!u.IsActive)
                e.CellStyle.ForeColor = FloraTheme.TextMuted;
        }

        private StaffUserDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as StaffUserDto : null;

        private void UpdateButtons()
        {
            var u = Selected();
            bool manageable = u != null && CanManageRow(u);
            bool staff = manageable && u!.Role != "Owner";

            btnEdit.Enabled = manageable;
            btnToggle.Enabled = staff;
            btnPassword.Enabled = staff;
            btnToggle.Text = u is { IsActive: false } ? "Activate" : "Deactivate";
        }

        private async Task EditAsync(StaffUserDto? user)
        {
            // Enterprise shops pick a branch; everyone else works at the main branch.
            var branches = new List<BranchDto>();

            if (_session.Has(Feature.Branching))
            {
                var result = await _branches.GetAllAsync();

                if (this.IsGone())
                    return;

                if (result.Success && result.Data != null)
                    branches = result.Data.Where(b => b.IsActive).ToList();
            }

            // A Manager only creates/edits Florists, and one assigned to a branch only at that branch.
            using var dialog = new UserEditForm(_service, user, branches, _session.Has(Feature.Branching),
                floristOnly: _session.IsManager,
                lockedBranchId: _session.IsManager && _session.IsBranchRestricted ? _session.BranchId : null);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private async Task ToggleAsync()
        {
            if (Selected() is not StaffUserDto u || u.Role == "Owner" || !CanManageRow(u))
                return;

            bool activate = !u.IsActive;

            if (!activate)
            {
                var confirm = MessageBox.Show(this,
                    $"Deactivate {u.FullName}?\n\nThey will be signed out and cannot sign in until you activate the account again.",
                    "Deactivate account", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            var result = await _service.SetActiveAsync(u.UserId, activate);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Account status", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }

        private async Task ResetPasswordAsync()
        {
            if (Selected() is not StaffUserDto u || u.Role == "Owner" || !CanManageRow(u))
                return;

            using var dialog = new ResetPasswordForm(_service, u);

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                MessageBox.Show(this, $"{u.FullName}'s password was changed. Give them the new password.",
                    "Reset Password", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
