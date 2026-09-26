using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
    /// Customer profile opened by the "View" button (replaces the fake read-only edit form).
    /// Shows contact details, purchase totals, preferences, occasions and purchase history,
    /// with Edit / + Sale / Activate-Deactivate buttons depending on the user's role.
    /// Place in: CRMFlorafern.winforms/Forms/CustomerProfileForm.cs
    /// </summary>
    public class CustomerProfileForm : Form
    {
        private const int CardX = 24;
        private const int ContentW = 892;

        private readonly CustomerService _service;
        private readonly SessionContext _session;
        private readonly int _customerId;

        private CustomerDetailDto? _detail;

        /// <summary>True if the customer was edited or (de)activated - the list should refresh.</summary>
        public bool Changed { get; private set; }

        /// <summary>True if the user pressed "+ Sale".</summary>
        public bool NewSaleRequested { get; private set; }

        // Layout
        private readonly Panel pnlBody = new();

        // Header card
        private readonly Panel pnlAvatar = new();
        private readonly Label lblName = new();
        private readonly PillLabel pillStatus = new();
        private readonly Label lblContact = new();
        private readonly Label lblAddress = new();
        private readonly RoundedButton btnEdit = new();
        private readonly RoundedButton btnSale = new();
        private readonly RoundedButton btnStatus = new();
        private readonly RoundedButton btnDelete = new();

        // Stat tiles
        private readonly Label lblPurchases = new();
        private readonly Label lblSpent = new();
        private readonly Label lblPoints = new();
        private readonly Label lblBalance = new();

        // Preferences
        private readonly Label lblFlowers = new();
        private readonly Label lblColors = new();
        private readonly Label lblArrangements = new();
        private readonly Label lblNotes = new();

        // Occasions + consent
        private readonly FlowLayoutPanel flowOccasions = new();
        private readonly Label lblPrivacy = new();
        private readonly Label lblMarketing = new();

        // History
        private readonly DataGridView gridHistory = new();
        private readonly Label lblNoHistory = new();

        public CustomerProfileForm(CustomerService service, SessionContext session, int customerId)
        {
            _service = service;
            _session = session;
            _customerId = customerId;

            BuildUi();

            Load += async (_, _) => await ReloadAsync();
        }

        // =========================================================
        // BUILD UI
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Customer Profile";
            ClientSize = new Size(940, 800);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            pnlBody.Dock = DockStyle.Fill;
            pnlBody.AutoScroll = true;
            pnlBody.AutoScrollMargin = new Size(0, 24);
            pnlBody.BackColor = FloraTheme.SoftBackground;
            Controls.Add(pnlBody);

            BuildHeaderCard(20);
            BuildStatTiles(188);
            BuildPreferencesCard(284);
            BuildOccasionsCard(284);
            BuildHistoryCard(592);

            ResumeLayout(false);
            PerformLayout();
        }

        private CardPanel NewCard(int x, int y, int width, int height, string? title)
        {
            var card = new CardPanel
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                Radius = 10
            };

            if (title != null)
            {
                card.Controls.Add(new Label
                {
                    Text = title,
                    Font = FloraTheme.Heading(12F),
                    ForeColor = FloraTheme.PrimaryDark,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(20, 14)
                });

                card.Controls.Add(new Panel
                {
                    Location = new Point(1, 44),
                    Size = new Size(width - 2, 1),
                    BackColor = FloraTheme.Border
                });
            }

            pnlBody.Controls.Add(card);
            return card;
        }

        private void BuildHeaderCard(int y)
        {
            var card = NewCard(CardX, y, ContentW, 148, null);

            pnlAvatar.Location = new Point(24, 28);
            pnlAvatar.Size = new Size(80, 80);
            pnlAvatar.BackColor = Color.White;
            pnlAvatar.Paint += PaintAvatar;

            lblName.Font = FloraTheme.Heading(18F);
            lblName.UseMnemonic = false;
            lblName.ForeColor = FloraTheme.PrimaryDark;
            lblName.AutoSize = false;
            lblName.Size = new Size(410, 32);
            lblName.Location = new Point(124, 24);
            lblName.AutoEllipsis = true;

            pillStatus.Location = new Point(126, 62);

            lblContact.Font = FloraTheme.Regular(9F);
            lblContact.ForeColor = FloraTheme.TextDark;
            lblContact.AutoSize = false;
            lblContact.AutoEllipsis = true;
            lblContact.Size = new Size(410, 20);
            lblContact.Location = new Point(126, 94);

            lblAddress.Font = FloraTheme.Regular(9F);
            lblAddress.ForeColor = FloraTheme.TextMuted;
            lblAddress.AutoSize = false;
            lblAddress.AutoEllipsis = true;
            lblAddress.Size = new Size(410, 20);
            lblAddress.Location = new Point(126, 116);

            btnEdit.Text = "Edit";
            btnEdit.Size = new Size(100, 34);
            btnEdit.Location = new Point(552, 28);
            FloraTheme.StyleSecondary(btnEdit);
            btnEdit.Click += BtnEdit_Click;
            btnEdit.Visible = _session.CanManageCustomers;

            btnSale.Text = "+ Sale";
            btnSale.Size = new Size(100, 34);
            btnSale.Location = new Point(660, 28);
            FloraTheme.StylePrimary(btnSale);
            btnSale.Click += BtnSale_Click;

            btnStatus.Text = "Deactivate";
            btnStatus.Size = new Size(100, 34);
            btnStatus.Location = new Point(768, 28);
            FloraTheme.StyleDanger(btnStatus);
            btnStatus.Click += BtnStatus_Click;
            btnStatus.Visible = _session.CanManageCustomers;

            btnDelete.Text = "Delete";
            btnDelete.Size = new Size(100, 30);
            btnDelete.Location = new Point(768, 70);
            FloraTheme.StyleDanger(btnDelete);
            btnDelete.Click += BtnDelete_Click;
            btnDelete.Visible = _session.CanManageCustomers;

            card.Controls.Add(pnlAvatar);
            card.Controls.Add(lblName);
            card.Controls.Add(pillStatus);
            card.Controls.Add(lblContact);
            card.Controls.Add(lblAddress);
            card.Controls.Add(btnEdit);
            card.Controls.Add(btnSale);
            card.Controls.Add(btnStatus);
            card.Controls.Add(btnDelete);
        }

        private void BuildStatTiles(int y)
        {
            int tileW = (ContentW - 3 * 16) / 4;

            AddTile(0, y, tileW, "Purchases", lblPurchases);
            AddTile(1, y, tileW, "Total Spent", lblSpent);
            AddTile(2, y, tileW, "Loyalty Points", lblPoints);
            AddTile(3, y, tileW, "Outstanding Balance", lblBalance);
        }

        private void AddTile(int index, int y, int width, string caption, Label valueLabel)
        {
            var tile = NewCard(CardX + index * (width + 16), y, width, 80, null);

            valueLabel.Font = FloraTheme.Heading(17F);
            valueLabel.ForeColor = FloraTheme.PrimaryDark;
            valueLabel.AutoSize = false;
            valueLabel.Size = new Size(width - 24, 32);
            valueLabel.Location = new Point(14, 12);
            valueLabel.Text = FloraTheme.Dash;

            var lblCaption = new Label
            {
                Text = caption,
                Font = FloraTheme.Regular(8.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                Location = new Point(16, 50)
            };

            tile.Controls.Add(valueLabel);
            tile.Controls.Add(lblCaption);
        }

        private void BuildPreferencesCard(int y)
        {
            var card = NewCard(CardX, y, 438, 292, "Preferences");

            AddPreferenceRow(card, "PREFERRED FLOWERS", lblFlowers, 56, 34);
            AddPreferenceRow(card, "PREFERRED COLORS", lblColors, 110, 34);
            AddPreferenceRow(card, "PREFERRED ARRANGEMENTS", lblArrangements, 164, 34);
            AddPreferenceRow(card, "NOTES", lblNotes, 218, 56);
        }

        private static void AddPreferenceRow(Control card, string caption, Label value, int y, int valueHeight)
        {
            card.Controls.Add(new Label
            {
                Text = caption,
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                Location = new Point(20, y)
            });

            value.Font = FloraTheme.Regular(9.5F);
            value.ForeColor = FloraTheme.TextDark;
            value.AutoSize = false;
            value.Size = new Size(396, valueHeight);
            value.Location = new Point(20, y + 16);
            value.Text = FloraTheme.Dash;

            card.Controls.Add(value);
        }

        private void BuildOccasionsCard(int y)
        {
            var card = NewCard(CardX + 438 + 16, y, 438, 292, "Important Occasions");

            flowOccasions.Location = new Point(20, 54);
            flowOccasions.Size = new Size(398, 186);
            flowOccasions.FlowDirection = FlowDirection.TopDown;
            flowOccasions.WrapContents = false;
            flowOccasions.AutoScroll = true;
            flowOccasions.BackColor = Color.White;

            lblPrivacy.Font = FloraTheme.Regular(8.5F);
            lblPrivacy.ForeColor = FloraTheme.TextMuted;
            lblPrivacy.AutoSize = false;
            lblPrivacy.Size = new Size(398, 18);
            lblPrivacy.Location = new Point(20, 250);

            lblMarketing.Font = FloraTheme.Regular(8.5F);
            lblMarketing.ForeColor = FloraTheme.TextMuted;
            lblMarketing.AutoSize = false;
            lblMarketing.Size = new Size(398, 18);
            lblMarketing.Location = new Point(20, 268);

            card.Controls.Add(flowOccasions);
            card.Controls.Add(lblPrivacy);
            card.Controls.Add(lblMarketing);
        }

        private void BuildHistoryCard(int y)
        {
            var card = NewCard(CardX, y, ContentW, 310, "Purchase History");

            FloraTheme.StyleGrid(gridHistory);

            gridHistory.Location = new Point(1, 45);
            gridHistory.Size = new Size(ContentW - 2, 250);
            gridHistory.BorderStyle = BorderStyle.None;
            gridHistory.AutoGenerateColumns = false;
            gridHistory.RowTemplate.Height = 40;

            gridHistory.Columns.Add(HistoryColumn("colTxn", "TRANSACTION", 110, DataGridViewContentAlignment.MiddleLeft));
            gridHistory.Columns.Add(HistoryColumn("colDate", "DATE", 100, DataGridViewContentAlignment.MiddleLeft));
            gridHistory.Columns.Add(HistoryColumn("colItems", "ITEMS", 260, DataGridViewContentAlignment.MiddleLeft));
            gridHistory.Columns.Add(HistoryColumn("colTotal", "TOTAL", 85, DataGridViewContentAlignment.MiddleRight));
            gridHistory.Columns.Add(HistoryColumn("colPaid", "PAID", 85, DataGridViewContentAlignment.MiddleRight));
            gridHistory.Columns.Add(HistoryColumn("colBalance", "BALANCE", 85, DataGridViewContentAlignment.MiddleRight));
            gridHistory.Columns.Add(HistoryColumn("colStatus", "STATUS", 90, DataGridViewContentAlignment.MiddleLeft));
            gridHistory.Columns.Add(HistoryColumn("colMethod", "PAYMENT", 80, DataGridViewContentAlignment.MiddleLeft));

            lblNoHistory.Text = "No purchases yet.";
            lblNoHistory.ForeColor = FloraTheme.TextMuted;
            lblNoHistory.AutoSize = true;
            lblNoHistory.Location = new Point(20, 62);
            lblNoHistory.Visible = false;

            card.Controls.Add(gridHistory);
            card.Controls.Add(lblNoHistory);
        }

        private static DataGridViewTextBoxColumn HistoryColumn(
            string name,
            string header,
            float weight,
            DataGridViewContentAlignment align)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 60,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            col.DefaultCellStyle.Alignment = align;
            col.HeaderCell.Style.Alignment = align;

            return col;
        }

        private void PaintAvatar(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var brush = new SolidBrush(FloraTheme.SoftPurple))
                g.FillEllipse(brush, 0, 0, pnlAvatar.Width - 1, pnlAvatar.Height - 1);

            g.SmoothingMode = old;

            using var font = FloraTheme.Bold(22F);

            TextRenderer.DrawText(
                g,
                _detail?.Initials ?? string.Empty,
                font,
                pnlAvatar.ClientRectangle,
                FloraTheme.Primary,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }

        // =========================================================
        // LOAD + SHOW
        // =========================================================

        private async Task ReloadAsync()
        {
            UseWaitCursor = true;

            try
            {
                var result = await _service.GetAsync(_customerId);

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(
                        this,
                        string.IsNullOrWhiteSpace(result.Message)
                            ? "Unable to load the customer."
                            : result.Message,
                        "Customer Profile",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);

                    if (_detail == null)
                        DialogResult = DialogResult.Cancel;

                    return;
                }

                _detail = result.Data;
                ShowDetail(_detail);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private static string Or(string? value, string fallback = FloraTheme.Dash) =>
            string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

        private void ShowDetail(CustomerDetailDto c)
        {
            Text = $"Customer Profile - {c.FullName}";

            // Header
            lblName.Text = c.FullName;
            pnlAvatar.Invalidate();

            if (c.IsActive)
                pillStatus.SetPill("active", FloraTheme.SuccessSoft, FloraTheme.Success);
            else
                pillStatus.SetPill("inactive", FloraTheme.NeutralSoft, FloraTheme.NeutralText);

            lblContact.Text =
                $"{Or(c.ContactNumber)}   {FloraTheme.Bullet}   {Or(c.Email)}";

            lblAddress.Text =
                $"{Or(c.Address)}   {FloraTheme.Bullet}   Customer since {c.CreatedAt:MMM d, yyyy}";

            btnStatus.Text = c.IsActive ? "Deactivate" : "Activate";

            // Tiles
            lblPurchases.Text = c.PurchaseCount.ToString();
            lblSpent.Text = FloraTheme.Money(c.TotalSpent);
            lblPoints.Text = $"{c.LoyaltyPoints:N0} pts";
            lblBalance.Text = c.OutstandingBalance > 0
                ? FloraTheme.Money(c.OutstandingBalance)
                : FloraTheme.Dash;
            lblBalance.ForeColor = c.OutstandingBalance > 0
                ? FloraTheme.Warning
                : FloraTheme.TextMuted;

            // Preferences
            lblFlowers.Text = Or(c.PreferredFlowerTypes);
            lblColors.Text = Or(c.PreferredColors);
            lblArrangements.Text = Or(c.ArrangementPreferences);
            lblNotes.Text = Or(c.Notes);

            // Occasions
            flowOccasions.SuspendLayout();
            flowOccasions.Controls.Clear();

            if (c.Occasions.Count == 0)
            {
                flowOccasions.Controls.Add(new Label
                {
                    Text = "No occasions recorded.",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true
                });
            }
            else
            {
                foreach (var o in c.Occasions)
                    flowOccasions.Controls.Add(BuildOccasionItem(o));
            }

            flowOccasions.ResumeLayout();

            // Consent
            lblPrivacy.Text = c.PrivacyConsent
                ? "Privacy consent: given" +
                  (c.ConsentDate.HasValue ? $" on {c.ConsentDate.Value:MMM d, yyyy}" : "")
                : "Privacy consent: not recorded";

            lblMarketing.Text = c.MarketingConsent
                ? "Marketing messages: allowed"
                : "Marketing messages: not allowed";

            // History
            gridHistory.Rows.Clear();

            foreach (var p in c.Purchases)
            {
                int i = gridHistory.Rows.Add(
                    p.Reference,
                    p.TransactionDate.ToString("yyyy-MM-dd"),
                    p.Items,
                    FloraTheme.Money(p.TotalAmount),
                    FloraTheme.Money(p.AmountPaid),
                    p.RemainingBalance > 0 ? FloraTheme.Money(p.RemainingBalance) : FloraTheme.Dash,
                    p.PaymentStatus,
                    p.PaymentMethod);

                var row = gridHistory.Rows[i];

                row.Cells["colTxn"].Style.ForeColor = FloraTheme.Primary;
                row.Cells["colTxn"].Style.Font = FloraTheme.Bold(9F);

                row.Cells["colBalance"].Style.ForeColor =
                    p.RemainingBalance > 0 ? FloraTheme.Warning : FloraTheme.TextMuted;

                row.Cells["colStatus"].Style.ForeColor =
                    p.RemainingBalance > 0 ? FloraTheme.Warning : FloraTheme.Success;
            }

            gridHistory.ClearSelection();
            lblNoHistory.Visible = c.Purchases.Count == 0;
        }

        private Control BuildOccasionItem(OccasionDto o)
        {
            string person = string.IsNullOrWhiteSpace(o.PersonAssociated)
                ? string.Empty
                : $" {FloraTheme.Bullet} {o.PersonAssociated!.Trim()}";

            var item = new Panel
            {
                Size = new Size(360, 44),
                Margin = new Padding(0, 0, 0, 6),
                BackColor = Color.White
            };

            item.Controls.Add(new Label
            {
                Text = $"{Or(o.OccasionType, "Other")}{person}",
                Font = FloraTheme.Bold(9.5F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(360, 20),
                Location = new Point(0, 0)
            });

            item.Controls.Add(new Label
            {
                Text = DescribeOccasion(o),
                Font = FloraTheme.Regular(8.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(360, 18),
                Location = new Point(0, 22)
            });

            return item;
        }

        private static string DescribeOccasion(OccasionDto o)
        {
            int days = DaysUntilNext(o.OccasionDate);

            string when = days == 0
                ? "today"
                : days == 1
                    ? "tomorrow"
                    : $"in {days} days";

            string reminder = o.ReminderEnabled ? "reminder on" : "reminder off";

            return $"{o.OccasionDate:MMMM d} (yearly) {FloraTheme.Bullet} {when} {FloraTheme.Bullet} {reminder}";
        }

        private static int DaysUntilNext(DateTime date)
        {
            DateTime today = DateTime.Today;

            int day = Math.Min(date.Day, DateTime.DaysInMonth(today.Year, date.Month));
            var next = new DateTime(today.Year, date.Month, day);

            if (next < today)
            {
                int year = today.Year + 1;
                day = Math.Min(date.Day, DateTime.DaysInMonth(year, date.Month));
                next = new DateTime(year, date.Month, day);
            }

            return (next - today).Days;
        }

        // =========================================================
        // BUTTONS
        // =========================================================

        private async void BtnEdit_Click(object? sender, EventArgs e)
        {
            if (_detail == null)
                return;

            using var dialog = new CustomerEditForm(_service, _detail);

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                Changed = true;
                await ReloadAsync();
            }
        }

        private void BtnSale_Click(object? sender, EventArgs e)
        {
            if (_detail == null)
                return;

            if (!_detail.IsActive)
            {
                MessageBox.Show(
                    this,
                    "This customer is inactive.\n\nActivate them first to record a sale.",
                    "Inactive customer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            NewSaleRequested = true;
            DialogResult = DialogResult.OK;
        }

        private async void BtnDelete_Click(object? sender, EventArgs e)
        {
            if (_detail == null)
                return;

            var confirm = MessageBox.Show(
                this,
                $"Permanently delete {_detail.FullName}?\n\n" +
                "This cannot be undone. Customers who already have sales cannot be deleted " +
                "(deactivate them instead).",
                "Delete customer",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
                return;

            UseWaitCursor = true;

            try
            {
                var result = await _service.DeleteAsync(_detail.CustomerId);

                if (!result.Success)
                {
                    MessageBox.Show(
                        this,
                        result.Message,
                        "Unable to delete customer",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);

                    return;
                }

                Changed = true;
                DialogResult = DialogResult.OK;
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private async void BtnStatus_Click(object? sender, EventArgs e)
        {
            if (_detail == null)
                return;

            bool deactivate = _detail.IsActive;

            string question = deactivate
                ? $"Deactivate {_detail.FullName}?\n\n" +
                  "Their purchase history and points are kept, but they will no longer " +
                  "be available for new sales."
                : $"Activate {_detail.FullName}?";

            var confirm = MessageBox.Show(
                this,
                question,
                deactivate ? "Deactivate customer" : "Activate customer",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            UseWaitCursor = true;

            try
            {
                var result = await _service.SetStatusAsync(_detail.CustomerId, !deactivate);

                if (!result.Success)
                {
                    MessageBox.Show(
                        this,
                        result.Message,
                        "Unable to change status",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);

                    return;
                }

                Changed = true;
            }
            finally
            {
                UseWaitCursor = false;
            }

            await ReloadAsync();
        }
    }
}
