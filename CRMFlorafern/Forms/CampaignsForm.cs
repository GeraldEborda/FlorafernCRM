using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Marketing Campaigns (Small and Enterprise plans): draft a message for an audience of consenting
    /// customers, check who it reaches, send it yourself, then Mark as Sent to keep a record.
    /// </summary>
    public class CampaignsForm : Form
    {
        private static readonly string[] Filters = { "All", "Draft", "Sent" };

        private readonly CampaignService _service;
        private List<CampaignDto> _all = new();

        private readonly ChipPicker chipFilter = new(Filters, 400);
        private readonly DataGridView grid = PageKit.Grid(
            ("CAMPAIGN", 24), ("CHANNEL", 9), ("AUDIENCE", 16), ("RECIPIENTS", 10), ("STATUS", 9), ("CREATED", 16), ("SENT", 16));

        private readonly RoundedButton btnView = PageKit.Button("View Recipients", 150);
        private readonly RoundedButton btnEdit = PageKit.Button("Edit", 90);
        private readonly RoundedButton btnSend = PageKit.Button("Mark as Sent", 140);
        private readonly RoundedButton btnDelete = PageKit.Button("Delete", 100);

        public CampaignsForm(ApiClient api)
        {
            _service = new CampaignService(api);

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();
            PageKit.SetupPage(this, "Marketing Campaigns");

            var btnNew = PageKit.Button("New Campaign", 160, primary: true, icon: IconKind.Megaphone);
            btnNew.Click += async (_, _) => await EditAsync(null);

            chipFilter.SingleSelect = true;
            chipFilter.BackColor = FloraTheme.SoftBackground;
            chipFilter.SelectValue("All");
            chipFilter.Location = new Point(0, 4);
            chipFilter.SelectionChanged += (_, _) => ApplyFilter();

            var chips = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.Transparent };
            chips.Controls.Add(chipFilter);

            FloraTheme.StylePrimary(btnSend);
            FloraTheme.StyleDanger(btnDelete);

            btnView.Click += async (_, _) => await ViewRecipientsAsync();
            btnEdit.Click += async (_, _) => { if (Selected() is { Status: "Draft" } c) await EditAsync(c); };
            btnSend.Click += async (_, _) => await MarkAsSentAsync();
            btnDelete.Click += async (_, _) => await DeleteAsync();

            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += (_, _) => UpdateButtons();
            grid.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await ViewRecipientsAsync(); };

            Controls.Add(PageKit.Card("CAMPAIGNS", grid, btnView, btnEdit, btnSend, btnDelete));
            Controls.Add(chips);
            Controls.Add(PageKit.Header("Marketing Campaigns",
                "Plan messages to your customers and keep a record of what was sent (consenting customers only)",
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
                    MessageBox.Show(this, result.Message, "Unable to load campaigns",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _all = result.Data;
                ApplyFilter();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void ApplyFilter()
        {
            string filter = chipFilter.SelectedValue;
            var list = filter == "All" ? _all : _all.Where(c => c.Status == filter).ToList();

            grid.Rows.Clear();

            foreach (var c in list)
            {
                int i = grid.Rows.Add(
                    c.Name,
                    c.Channel,
                    c.AudienceLabel,
                    c.Status == "Sent" ? c.RecipientCount.ToString("N0") : $"{c.RecipientCount:N0} now",
                    c.Status,
                    $"{c.CreatedAt.ToLocalTime():MMM d, yyyy}  {c.CreatedBy}".Trim(),
                    c.SentAt is DateTime sent ? $"{sent.ToLocalTime():MMM d, yyyy}  {c.SentBy}".Trim() : FloraTheme.Dash);

                grid.Rows[i].Tag = c;
            }

            grid.ClearSelection();
            UpdateButtons();
        }

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not CampaignDto c)
                return;

            if (e.ColumnIndex == 0)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == 4)
                e.CellStyle.ForeColor = c.Status == "Sent" ? FloraTheme.Success : FloraTheme.Warning;
        }

        private CampaignDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as CampaignDto : null;

        private void UpdateButtons()
        {
            var c = Selected();
            bool draft = c is { Status: "Draft" };

            btnView.Enabled = c != null;
            btnEdit.Enabled = btnSend.Enabled = btnDelete.Enabled = draft;
        }

        private async Task EditAsync(CampaignDto? campaign)
        {
            var audiences = await _service.GetAudiencesAsync();

            if (this.IsGone())
                return;

            if (!audiences.Success || audiences.Data == null)
            {
                MessageBox.Show(this, audiences.Message, "Unable to load audiences", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using var dialog = new CampaignEditForm(_service, audiences.Data, campaign);

            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadAsync();
        }

        private async Task ViewRecipientsAsync()
        {
            if (Selected() is not CampaignDto c)
                return;

            var result = await _service.GetRecipientsAsync(c.CampaignId);

            if (this.IsGone())
                return;

            if (!result.Success || result.Data == null)
            {
                MessageBox.Show(this, result.Message, "Unable to load recipients", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using var dialog = new CampaignRecipientsForm(c, result.Data);
            dialog.ShowDialog(this);
        }

        private async Task MarkAsSentAsync()
        {
            if (Selected() is not { Status: "Draft" } c)
                return;

            var confirm = MessageBox.Show(this,
                $"Mark \"{c.Name}\" as sent to {c.RecipientCount:N0} customer{(c.RecipientCount == 1 ? "" : "s")} by {c.Channel}?\n\n" +
                "Do this after you have sent the message. The list of recipients is saved and the campaign can no longer be edited.",
                "Mark as Sent", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var result = await _service.MarkAsSentAsync(c.CampaignId);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Mark as Sent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }

        private async Task DeleteAsync()
        {
            if (Selected() is not { Status: "Draft" } c)
                return;

            var confirm = MessageBox.Show(this, $"Delete the draft \"{c.Name}\"?", "Delete campaign",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var result = await _service.DeleteAsync(c.CampaignId);

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Delete campaign", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }
    }
}
