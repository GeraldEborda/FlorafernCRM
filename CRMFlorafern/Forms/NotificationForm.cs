using System;
using System.Collections.Generic;
using System.Drawing;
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
    /// Notifications: upcoming birthdays / anniversaries, overdue balances and system messages.
    /// Create it with:  new NotificationsForm(apiClient, sessionContext)
    /// </summary>
    public class NotificationsForm : Form
    {
        private const int RowHeight = 84;

        private static readonly string[] Filters =
            { "All", "Unread", "Birthdays", "Anniversaries", "Balance", "System" };

        private readonly NotificationService _service;
        private readonly CustomerService _customers;
        private readonly SessionContext _session;

        private List<NotificationDto> _all = new();

        private readonly Label lblTitle = new();
        private readonly Label lblCount = new();
        private readonly RoundedButton btnMarkAll = new();
        private readonly RoundedButton btnSendPending = new();
        private readonly ChipPicker chipFilter = new(Filters, 700);
        private readonly Panel pnlList = new();

        public NotificationsForm(ApiClient api, SessionContext session)
        {
            _service = new NotificationService(api);
            _customers = new CustomerService(api);
            _session = session;

            BuildUi();

            Load += async (_, _) => await LoadAsync();
        }

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Notifications";
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(4, 0, 4, 4);
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(900, 550);
            StartPosition = FormStartPosition.CenterScreen;

            lblTitle.Text = "Notifications";
            lblTitle.Font = FloraTheme.Heading(20F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(0, 4);

            lblCount.Text = "Loading" + FloraTheme.Ellipsis;
            lblCount.ForeColor = FloraTheme.TextMuted;
            lblCount.AutoSize = true;
            lblCount.UseMnemonic = false;
            lblCount.Location = new Point(2, 46);

            var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            titlePanel.Controls.Add(lblTitle);
            titlePanel.Controls.Add(lblCount);

            btnMarkAll.Text = "Mark all read";
            btnMarkAll.Size = new Size(130, 40);
            btnMarkAll.Margin = new Padding(0, 0, 10, 0);
            FloraTheme.StyleSecondary(btnMarkAll);
            btnMarkAll.Click += BtnMarkAll_Click;

            btnSendPending.Text = "Send Reminder";
            btnSendPending.Icon = _session.Has(Feature.Actions) ? IconKind.Bell : IconKind.Lock;
            btnSendPending.Size = new Size(160, 40);
            btnSendPending.Margin = new Padding(0);
            FloraTheme.StylePrimary(btnSendPending);
            btnSendPending.Click += BtnSendPending_Click;

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0)
            };
            buttons.Controls.Add(btnMarkAll);
            buttons.Controls.Add(btnSendPending);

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
            header.Controls.Add(buttons, 1, 0);

            chipFilter.SingleSelect = true;
            chipFilter.BackColor = FloraTheme.SoftBackground;
            chipFilter.SelectValue("All");
            chipFilter.Location = new Point(0, 4);
            chipFilter.SelectionChanged += (_, _) => Render();

            var chips = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.Transparent
            };
            chips.Controls.Add(chipFilter);

            pnlList.Dock = DockStyle.Fill;
            pnlList.AutoScroll = true;
            pnlList.BackColor = FloraTheme.SoftBackground;
            pnlList.Resize += (_, _) => PlaceRows();

            // Docking: first added = docked last (Fill).
            Controls.Add(pnlList);
            Controls.Add(chips);
            Controls.Add(header);

            ResumeLayout(false);
            PerformLayout();
        }

        // =========================================================
        // LOAD + RENDER
        // =========================================================

        private async Task LoadAsync()
        {
            Cursor = Cursors.WaitCursor;

            try
            {
                var result = await _service.GetAllAsync();

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    lblCount.Text = "Could not load notifications.";
                    MessageBox.Show(this, result.Message, "Unable to load notifications",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _all = result.Data ?? new List<NotificationDto>();
                Render();
            }
            finally
            {
                if (!this.IsGone())
                    Cursor = Cursors.Default;
            }
        }

        private void UpdateCounts()
        {
            int unread = _all.Count(n => !n.IsRead);
            lblCount.Text = $"{unread} unread {FloraTheme.Bullet} {_all.Count} total";
        }

        private void Render()
        {
            UpdateCounts();

            string filter = chipFilter.SelectedValue;

            IEnumerable<NotificationDto> query = _all;

            switch (filter)
            {
                case "Unread": query = query.Where(n => !n.IsRead); break;
                case "Birthdays": query = query.Where(n => n.Type == "Birthday"); break;
                case "Anniversaries": query = query.Where(n => n.Type == "Anniversary"); break;
                case "Balance": query = query.Where(n => n.Type == "Balance"); break;
                case "System": query = query.Where(n => n.Type == "System" || n.Type == "Loyalty"); break;
            }

            var list = query.ToList();

            pnlList.SuspendLayout();

            foreach (Control old in pnlList.Controls.Cast<Control>().ToList())
            {
                pnlList.Controls.Remove(old);
                old.Dispose();
            }

            foreach (var n in list)
            {
                var item = n;

                var row = new NotificationRow
                {
                    Kind = item.Type,
                    Title = item.Title,
                    Message = item.Message,
                    DateText = item.SentAt.HasValue && item.Status == "sent"
                        ? $"Sent {item.SentAt.Value.ToLocalTime():yyyy-MM-dd h:mm tt}"
                        : item.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd"),
                    Status = (item.Type is "Birthday" or "Anniversary" or "Occasion" or "Balance") ? item.Status : string.Empty,
                    Unread = !item.IsRead,
                    CanView = item.CustomerId.HasValue,
                    Height = RowHeight
                };

                row.RowClicked += async (_, _) => await MarkReadAsync(item);
                row.ViewClicked += async (_, _) => await OpenCustomerAsync(item);

                pnlList.Controls.Add(row);
            }

            if (list.Count == 0)
            {
                pnlList.Controls.Add(new Label
                {
                    Text = "No notifications here.",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(4, 12)
                });
            }

            pnlList.ResumeLayout();
            PlaceRows();
        }

        private void PlaceRows()
        {
            int width = Math.Max(300, pnlList.ClientSize.Width - 4);
            int y = 0;

            foreach (var row in pnlList.Controls.OfType<NotificationRow>())
            {
                row.SetBounds(0, y, width, RowHeight);
                y += RowHeight + 2;
            }
        }

        // =========================================================
        // ACTIONS
        // =========================================================

        private async Task MarkReadAsync(NotificationDto n)
        {
            if (n.IsRead)
                return;

            var result = await _service.MarkReadAsync(n.NotificationId);

            if (this.IsGone())
                return;

            if (!result.Success)
                return;

            n.IsRead = true;
            Render();
        }

        private async Task OpenCustomerAsync(NotificationDto n)
        {
            if (!n.CustomerId.HasValue)
                return;

            using (var dialog = new CustomerProfileForm(_customers, _session, n.CustomerId.Value))
                dialog.ShowDialog(this);

            await MarkReadAsync(n);
        }

        private async void BtnMarkAll_Click(object? sender, EventArgs e)
        {
            if (_all.All(n => n.IsRead))
                return;

            var result = await _service.MarkAllReadAsync();

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Mark all read", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            foreach (var n in _all)
                n.IsRead = true;

            Render();
        }

        private async void BtnSendPending_Click(object? sender, EventArgs e)
        {
            if (!PlanGate.Allow(this, _session, Feature.Actions, "Sending reminders"))
                return;

            int pending = _all.Count(n =>
                n.Status == "pending" && (n.Type is "Birthday" or "Anniversary" or "Occasion"));

            if (pending == 0)
            {
                MessageBox.Show(
                    this,
                    "There are no pending birthday or anniversary reminders.",
                    "Send Reminder",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                this,
                $"Record {pending} pending reminder{(pending == 1 ? "" : "s")} as sent?\n\n" +
                "Use this after you have messaged the customers. To review or edit a single message, " +
                "open Occasions & Reminders instead.",
                "Send Reminder",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var result = await _service.SendPendingAsync();

            if (this.IsGone())
                return;

            if (!result.Success)
            {
                MessageBox.Show(this, result.Message, "Send Reminder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            await LoadAsync();
        }
    }
}
