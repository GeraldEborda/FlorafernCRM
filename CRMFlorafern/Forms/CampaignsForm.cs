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
    /// customers and check who it reaches. Email campaigns are sent from here (Send Email, with a result
    /// per recipient); SMS and Facebook campaigns you send yourself, then Mark as Sent keeps a record.
    /// </summary>
    public class CampaignsForm : Form
    {
        private static readonly string[] Filters = { "All", "Draft", "Sent" };

        /// <summary>How often a campaign that is Sending is asked for its progress.</summary>
        private const int PollMilliseconds = 1500;

        private readonly CampaignService _service;
        private List<CampaignDto> _all = new();

        // The campaigns this screen is following while their emails go out.
        private readonly HashSet<int> _following = new();

        private readonly ChipPicker chipFilter = new(Filters, 400);
        private readonly DataGridView grid = PageKit.Grid(
            ("CAMPAIGN", 24), ("CHANNEL", 9), ("AUDIENCE", 16), ("RECIPIENTS", 17), ("STATUS", 9), ("CREATED", 16), ("SENT", 16));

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
            btnSend.Click += async (_, _) =>
            {
                if (Selected() is { Channel: "Email" })
                    await SendEmailAsync();
                else
                    await MarkAsSentAsync();
            };
            btnDelete.Click += async (_, _) => await DeleteAsync();

            grid.CellFormatting += Grid_CellFormatting;
            grid.SelectionChanged += (_, _) => UpdateButtons();
            grid.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await ViewRecipientsAsync(); };

            Controls.Add(PageKit.Card("CAMPAIGNS", grid, btnView, btnEdit, btnSend, btnDelete));
            Controls.Add(chips);
            Controls.Add(PageKit.Header("Marketing Campaigns",
                "Email your customers, or plan SMS and Facebook messages and keep a record (consenting customers only)",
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

                // Opened (or reloaded) while a campaign is still being emailed: show its progress.
                foreach (var sending in _all.Where(c => c.Status == CampaignStatus.Sending && !_following.Contains(c.CampaignId)).ToList())
                    _ = FollowAsync(sending.CampaignId);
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
            // A campaign being sent is listed under Sent (it is no longer a draft).
            var list = filter == "All" ? _all
                : _all.Where(c => filter == "Draft" ? c.Status == CampaignStatus.Draft : c.Status != CampaignStatus.Draft).ToList();

            int keepId = Selected()?.CampaignId ?? 0;

            grid.Rows.Clear();

            foreach (var c in list)
            {
                int i = grid.Rows.Add(
                    c.Name,
                    c.Channel,
                    c.AudienceLabel,
                    RecipientsText(c),
                    c.Status == CampaignStatus.Sending ? "Sending..." : c.Status,
                    $"{c.CreatedAt.ToLocalTime():MMM d, yyyy}  {c.CreatedBy}".Trim(),
                    c.SentAt is DateTime sent ? $"{sent.ToLocalTime():MMM d, yyyy}  {c.SentBy}".Trim() : FloraTheme.Dash);

                grid.Rows[i].Tag = c;
            }

            grid.ClearSelection();

            // Keep the selection across the progress refreshes.
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (keepId != 0 && row.Tag is CampaignDto kept && kept.CampaignId == keepId)
                {
                    row.Selected = true;
                    break;
                }
            }

            UpdateButtons();
        }

        /// <summary>
        /// The RECIPIENTS column. Draft: "25 now" (who it would reach). Being emailed: "12 of 40 so far".
        /// Emailed: "Sent to 38 of 40, 2 failed". Marked as sent by hand: just how many.
        /// </summary>
        private static string RecipientsText(CampaignDto c) =>
            c.Status == CampaignStatus.Draft ? $"{c.RecipientCount:N0} now"
            : c.Status == CampaignStatus.Sending ? $"{c.SentCount + c.FailedCount:N0} of {c.RecipientCount:N0} so far"
            : c.Emailed ? EmailSummary(c)
            : c.RecipientCount.ToString("N0");

        /// <summary>"Sent to 38 of 40, 2 failed".</summary>
        private static string EmailSummary(CampaignDto c) =>
            $"Sent to {c.SentCount:N0} of {c.RecipientCount:N0}, {c.FailedCount:N0} failed";

        private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.CellStyle == null || grid.Rows[e.RowIndex].Tag is not CampaignDto c)
                return;

            if (e.ColumnIndex == 0)
                e.CellStyle.Font = FloraTheme.Bold(9F);

            if (e.ColumnIndex == 4)
                e.CellStyle.ForeColor = c.Status == CampaignStatus.Sent ? FloraTheme.Success : FloraTheme.Warning;

            // Failures stand out: View Recipients shows who and why.
            if (e.ColumnIndex == 3 && c.Emailed && c.Status == CampaignStatus.Sent && c.FailedCount > 0)
                e.CellStyle.ForeColor = FloraTheme.Danger;
        }

        private CampaignDto? Selected() =>
            grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as CampaignDto : null;

        private void UpdateButtons()
        {
            var c = Selected();
            bool draft = c is { Status: "Draft" };

            btnView.Enabled = c != null;
            btnEdit.Enabled = btnSend.Enabled = btnDelete.Enabled = draft;

            // Email campaigns are sent by the app; SMS and Facebook are sent by hand and then recorded.
            btnSend.Text = c is { Channel: "Email" } ? "Send Email" : "Mark as Sent";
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

        // =========================================================
        // SEND EMAIL (Email campaigns)
        // =========================================================

        private async Task SendEmailAsync()
        {
            if (Selected() is not { Status: "Draft", Channel: "Email" } c)
                return;

            // Off until this is over, so a double click cannot start it twice (the API refuses a second send too).
            btnSend.Enabled = false;

            try
            {
                var settings = await _service.GetEmailSettingsAsync();

                if (this.IsGone())
                    return;

                if (!settings.Success || settings.Data == null)
                {
                    MessageBox.Show(this, settings.Message, "Send Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!settings.Data.Configured)
                {
                    MessageBox.Show(this,
                        "Email sending is not set up on the server yet, so this campaign cannot be sent.\n\n" +
                        "Ask the administrator to add the Smtp settings (Host, Port, Username, Password, FromAddress) " +
                        "to the API's configuration, then try again.",
                        "Email is not set up", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string who = $"{c.RecipientCount:N0} customer{(c.RecipientCount == 1 ? "" : "s")}";
                string redirect = settings.Data.RedirectAllTo;

                var confirm = MessageBox.Show(this,
                    $"Send \"{c.Name}\" by email to {who} now?\n\n" +
                    (redirect.Length > 0
                        ? $"DEMO MODE: every email goes to {redirect} instead of the customers. Each one says who it was meant for.\n\n"
                        : "The emails go to the customers' own addresses.\n\n") +
                    "The list of recipients is saved and the campaign can no longer be edited or sent again.",
                    "Send Email", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes || this.IsGone())
                    return;

                var result = await _service.SendEmailAsync(c.CampaignId);

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    MessageBox.Show(this, result.Message, "Send Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    await LoadAsync();
                    return;
                }

                // The reload finds it Sending and follows it in the list; the screen stays usable meanwhile.
                await LoadAsync();
            }
            finally
            {
                if (!this.IsGone())
                    UpdateButtons();
            }
        }

        /// <summary>
        /// Refreshes one campaign's row while it is Sending ("12 of 40 so far"), then says how it went.
        /// The emails are sent by the server, so closing this screen does not stop them.
        /// </summary>
        private async Task FollowAsync(int campaignId)
        {
            if (!_following.Add(campaignId))
                return;

            try
            {
                while (true)
                {
                    await Task.Delay(PollMilliseconds);

                    if (this.IsGone())
                        return;

                    var result = await _service.GetAsync(campaignId);

                    if (this.IsGone())
                        return;

                    // A failed check (network) is just tried again; a campaign that is gone ends the follow.
                    if (!result.Success || result.Data == null)
                    {
                        if (result.StatusCode == System.Net.HttpStatusCode.NotFound)
                            return;

                        continue;
                    }

                    var fresh = result.Data;
                    int index = _all.FindIndex(c => c.CampaignId == campaignId);

                    if (index >= 0)
                        _all[index] = fresh;

                    ApplyFilter();

                    if (fresh.Status == CampaignStatus.Sending)
                        continue;

                    MessageBox.Show(this,
                        $"\"{fresh.Name}\"\n\n{EmailSummary(fresh)}." +
                        (fresh.FailedCount > 0 ? "\n\nOpen View Recipients to see who was not reached and why." : string.Empty),
                        "Send Email", MessageBoxButtons.OK,
                        fresh.FailedCount > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                    return;
                }
            }
            finally
            {
                _following.Remove(campaignId);
            }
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
