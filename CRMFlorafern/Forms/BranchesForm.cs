using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Branches (Enterprise plan): the shop's branches and which branch each staff member works at.
    /// Owner and Manager can view the branches; only the Owner can add, edit, (de)activate branches
    /// and move staff.
    /// Create it with:  new BranchesForm(apiClient, sessionContext)
    /// </summary>
    public class BranchesForm : Form
    {
        private readonly BranchService _service;
        private readonly SessionContext _session;

        private List<BranchDto> _branches = new();

        private readonly Label lblTitle = new();
        private readonly Label lblSubtitle = new();
        private readonly RoundedButton btnNew = new();

        private readonly DataGridView gridBranches = new();
        private readonly RoundedButton btnEdit = new();
        private readonly RoundedButton btnToggle = new();

        private readonly DataGridView gridStaff = new();
        private readonly RoundedButton btnAssign = new();

        /// <summary>Raised after a branch was added, renamed or (de)activated, so the header picker can refresh.</summary>
        public event Action? BranchesChanged;

        public BranchesForm(ApiClient api, SessionContext session)
        {
            _service = new BranchService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private bool CanManage => _session.IsOwner;

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Branches";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);

            lblTitle.Text = "Branches";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblSubtitle.Text = CanManage
                ? "Your shop's branches and which staff work at each one"
                : "Your shop's branches";
            lblSubtitle.ForeColor = FloraTheme.TextMuted;
            lblSubtitle.AutoSize = true;
            lblSubtitle.UseMnemonic = false;
            lblSubtitle.Location = new Point(2, 46);

            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblSubtitle);

            btnNew.Text = "New Branch";
            btnNew.Icon = IconKind.Plus;
            btnNew.Size = new Size(150, 40);
            btnNew.Anchor = AnchorStyles.Right;
            btnNew.Margin = new Padding(0);
            btnNew.Visible = CanManage;
            FloraTheme.StylePrimary(btnNew);
            btnNew.Click += async (_, _) => await EditBranchAsync(null);

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 78,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            header.Controls.Add(titlePanel, 0, 0);
            header.Controls.Add(btnNew, 1, 0);

            // ---- branches card ----

            BuildBranchGrid();

            btnEdit.Text = "Edit";
            btnEdit.Size = new Size(100, 36);
            FloraTheme.StyleSecondary(btnEdit);
            btnEdit.Click += async (_, _) =>
            {
                if (SelectedBranch() is BranchDto b)
                    await EditBranchAsync(b);
            };

            btnToggle.Text = "Deactivate";
            btnToggle.Size = new Size(120, 36);
            FloraTheme.StyleSecondary(btnToggle);
            btnToggle.Click += async (_, _) => await ToggleBranchAsync();

            var branchCard = BuildCard("BRANCHES", gridBranches, CanManage ? new Control[] { btnEdit, btnToggle } : Array.Empty<Control>());

            // ---- staff card (Owner only) ----

            BuildStaffGrid();

            btnAssign.Text = "Change Branch";
            btnAssign.Size = new Size(140, 36);
            FloraTheme.StyleSecondary(btnAssign);
            btnAssign.Click += async (_, _) => await AssignStaffAsync();

            var staffCard = BuildCard("STAFF", gridStaff, new Control[] { btnAssign });

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = CanManage ? 2 : 1,
                BackColor = Color.Transparent
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            body.Controls.Add(branchCard, 0, 0);

            if (CanManage)
            {
                body.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
                body.Controls.Add(staffCard, 0, 1);
            }

            Controls.Add(body);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        /// <summary>A white card with a small caption, the grid, and a row of buttons underneath.</summary>
        private static CardPanel BuildCard(string caption, DataGridView grid, Control[] buttons)
        {
            var card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10),
                Padding = new Padding(1, 1, 1, 8)
            };

            var top = new Label
            {
                Text = caption,
                Font = FloraTheme.Bold(8F),
                ForeColor = FloraTheme.TextMuted,
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(14, 12, 0, 0),
                UseMnemonic = false
            };

            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = buttons.Length > 0 ? 48 : 0,
                Padding = new Padding(12, 8, 0, 0),
                BackColor = Color.White
            };
            foreach (var b in buttons)
            {
                b.Margin = new Padding(0, 0, 8, 0);
                bar.Controls.Add(b);
            }

            grid.Dock = DockStyle.Fill;

            // Docking: first added = docked last (Fill).
            card.Controls.Add(grid);
            card.Controls.Add(bar);
            card.Controls.Add(top);
            return card;
        }

        private void BuildBranchGrid()
        {
            FloraTheme.StyleGrid(gridBranches);
            gridBranches.AutoGenerateColumns = false;

            AddColumn(gridBranches, "BRANCH", 30);
            AddColumn(gridBranches, "ADDRESS", 35);
            AddColumn(gridBranches, "CONTACT", 15);
            AddColumn(gridBranches, "STAFF", 8);
            AddColumn(gridBranches, "STATUS", 12);

            gridBranches.CellFormatting += GridBranches_CellFormatting;
            gridBranches.SelectionChanged += (_, _) => UpdateButtons();
            gridBranches.CellDoubleClick += async (_, e) =>
            {
                if (CanManage && e.RowIndex >= 0 && SelectedBranch() is BranchDto b)
                    await EditBranchAsync(b);
            };
        }

        private void BuildStaffGrid()
        {
            FloraTheme.StyleGrid(gridStaff);
            gridStaff.AutoGenerateColumns = false;

            AddColumn(gridStaff, "NAME", 30);
            AddColumn(gridStaff, "USERNAME", 25);
            AddColumn(gridStaff, "ROLE", 15);
            AddColumn(gridStaff, "BRANCH", 30);

            gridStaff.SelectionChanged += (_, _) => UpdateButtons();
            gridStaff.CellDoubleClick += async (_, e) =>
            {
                if (e.RowIndex >= 0)
                    await AssignStaffAsync();
            };
        }

        private static void AddColumn(DataGridView grid, string header, float weight)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                FillWeight = weight,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }

        // =========================================================
        // LOAD
        // =========================================================

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var branches = await _service.GetAllAsync();

                if (!branches.Success || branches.Data == null)
                {
                    MessageBox.Show(this, branches.Message, "Unable to load branches",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _branches = branches.Data;
                FillBranches();

                if (CanManage)
                {
                    var staff = await _service.GetStaffAsync();

                    if (!staff.Success || staff.Data == null)
                    {
                        MessageBox.Show(this, staff.Message, "Unable to load staff",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    FillStaff(staff.Data);
                }
            }
            finally
            {
                Cursor = Cursors.Default;
                UpdateButtons();
            }
        }

        private void FillBranches()
        {
            int? keep = SelectedBranch()?.BranchId;

            gridBranches.Rows.Clear();

            foreach (var b in _branches)
            {
                int i = gridBranches.Rows.Add(
                    b.IsMain ? $"{b.Name}  (main)" : b.Name,
                    string.IsNullOrWhiteSpace(b.Address) ? FloraTheme.Dash : b.Address,
                    string.IsNullOrWhiteSpace(b.ContactNumber) ? FloraTheme.Dash : b.ContactNumber,
                    b.StaffCount,
                    b.IsActive ? "Active" : "Inactive");

                gridBranches.Rows[i].Tag = b;

                if (b.BranchId == keep)
                    gridBranches.Rows[i].Selected = true;
            }

            if (keep == null)
                gridBranches.ClearSelection();
        }

        private void FillStaff(List<StaffBranchDto> staff)
        {
            gridStaff.Rows.Clear();

            foreach (var s in staff)
            {
                int i = gridStaff.Rows.Add(
                    s.IsActive ? s.FullName : $"{s.FullName}  (inactive)",
                    s.Username,
                    s.Role,
                    s.BranchName);

                gridStaff.Rows[i].Tag = s;
            }

            gridStaff.ClearSelection();
        }

        private void GridBranches_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || gridBranches.Rows[e.RowIndex].Tag is not BranchDto b)
                return;

            if (e.ColumnIndex == 0)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == 4)
                e.CellStyle.ForeColor = b.IsActive ? FloraTheme.Success : FloraTheme.TextMuted;

            if (!b.IsActive && e.ColumnIndex < 4)
                e.CellStyle.ForeColor = FloraTheme.TextMuted;
        }

        private BranchDto? SelectedBranch() =>
            gridBranches.SelectedRows.Count > 0 ? gridBranches.SelectedRows[0].Tag as BranchDto : null;

        private StaffBranchDto? SelectedStaff() =>
            gridStaff.SelectedRows.Count > 0 ? gridStaff.SelectedRows[0].Tag as StaffBranchDto : null;

        private void UpdateButtons()
        {
            var b = SelectedBranch();

            btnEdit.Enabled = b != null;
            btnToggle.Enabled = b != null && !(b.IsMain && b.IsActive);
            btnToggle.Text = b is { IsActive: false } ? "Activate" : "Deactivate";

            btnAssign.Enabled = SelectedStaff() != null;
        }

        // =========================================================
        // ACTIONS
        // =========================================================

        private async Task EditBranchAsync(BranchDto? branch)
        {
            using var dialog = new BranchEditForm(_service, branch);

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            await LoadAsync();
            BranchesChanged?.Invoke();
        }

        private async Task ToggleBranchAsync()
        {
            if (SelectedBranch() is not BranchDto b)
                return;

            bool activate = !b.IsActive;

            if (!activate)
            {
                var confirm = MessageBox.Show(this,
                    $"Deactivate {b.Name}?\n\nNo new sales can be recorded there. Its past sales stay in the reports.",
                    "Deactivate branch", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            var result = await _service.SetActiveAsync(b.BranchId, activate);

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, activate ? "Activate branch" : "Deactivate branch",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
            BranchesChanged?.Invoke();
        }

        private async Task AssignStaffAsync()
        {
            if (SelectedStaff() is not StaffBranchDto staff)
                return;

            if (staff.Role == "Owner")
            {
                MessageBox.Show(this, "Owners always work across all branches.", "Change Branch",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dialog = new AssignBranchForm(_service, staff, _branches.Where(b => b.IsActive).ToList());

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }
    }
}
