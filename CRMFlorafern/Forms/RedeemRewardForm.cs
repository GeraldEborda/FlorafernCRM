using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Redeem a loyalty reward for a customer: pick the customer (same search list as New Sale),
    /// see their points, and spend them on the reward. Redeem is only enabled when they can afford it.
    /// Place in: CRMFlorafern.winforms/Forms/RedeemRewardForm.cs
    /// </summary>
    public class RedeemRewardForm : Form
    {
        private readonly LoyaltyService _service;
        private readonly CustomerService _customerService;
        private readonly LoyaltyRewardDto _reward;

        private List<CustomerListItemDto> _customers = new();
        private CustomerListItemDto? _customer;

        private readonly RoundedTextBox txtSearch = new();
        private readonly ListBox lstCustomers = new();
        private readonly Label lblPoints = new();
        private readonly Label lblError = new();
        private readonly RoundedButton btnRedeem = new();
        private readonly RoundedButton btnCancel = new();

        public RedeemRewardForm(LoyaltyService service, CustomerService customerService, LoyaltyRewardDto reward)
        {
            _service = service;
            _customerService = customerService;
            _reward = reward;

            BuildUi();
            UpdateSelection();

            Load += async (_, _) => await LoadCustomersAsync();
        }

        private bool CanAfford => _customer != null && _customer.LoyaltyPoints >= _reward.PointsRequired;

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Redeem Reward";
            Icon = Branding.AppIcon;
            ClientSize = new Size(520, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = $"Redeem \"{_reward.Name}\"",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Size = new Size(472, 32),
                Location = new Point(24, 18)
            });

            Controls.Add(new Label
            {
                Text = $"{_reward.PointsRequired:N0} points. Choose the customer who is claiming it.",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(26, 54)
            });

            txtSearch.Icon = IconKind.Search;
            txtSearch.PlaceholderText = "Search customer by name" + FloraTheme.Ellipsis;
            txtSearch.Location = new Point(24, 84);
            txtSearch.Width = 472;
            txtSearch.TextChanged += (_, _) => FillCustomerList();
            Controls.Add(txtSearch);

            lstCustomers.Location = new Point(24, 132);
            lstCustomers.Size = new Size(472, 290);
            lstCustomers.BorderStyle = BorderStyle.None;
            lstCustomers.BackColor = Color.White;
            lstCustomers.DrawMode = DrawMode.OwnerDrawFixed;
            lstCustomers.ItemHeight = 58;
            lstCustomers.IntegralHeight = false;
            lstCustomers.DrawItem += LstCustomers_DrawItem;
            lstCustomers.SelectedIndexChanged += (_, _) =>
            {
                _customer = lstCustomers.SelectedItem as CustomerListItemDto;
                UpdateSelection();
            };
            Controls.Add(lstCustomers);

            lblPoints.AutoSize = false;
            lblPoints.Size = new Size(472, 22);
            lblPoints.Location = new Point(24, 432);
            lblPoints.Font = FloraTheme.Bold(9F);
            lblPoints.UseMnemonic = false;
            Controls.Add(lblPoints);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(472, 34);
            lblError.Location = new Point(24, 458);
            lblError.UseMnemonic = false;
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 500);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnRedeem.Text = "Redeem Reward";
            btnRedeem.Size = new Size(160, 40);
            btnRedeem.Location = new Point(ClientSize.Width - 24 - 160, 500);
            FloraTheme.StylePrimary(btnRedeem);
            btnRedeem.Click += BtnRedeem_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnRedeem);

            ResumeLayout(false);
            PerformLayout();
        }

        private async System.Threading.Tasks.Task LoadCustomersAsync()
        {
            UseWaitCursor = true;

            try
            {
                var result = await _customerService.GetAllAsync();

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                _customers = (result.Data ?? new List<CustomerListItemDto>())
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.FullName)
                    .ToList();

                FillCustomerList();
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void FillCustomerList()
        {
            string term = txtSearch.Text.Trim();
            int keep = _customer?.CustomerId ?? 0;

            var list = string.IsNullOrEmpty(term)
                ? _customers
                : _customers.Where(c =>
                        c.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        c.ContactNumber.Contains(term, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            lstCustomers.BeginUpdate();
            lstCustomers.Items.Clear();

            foreach (var c in list)
                lstCustomers.Items.Add(c);

            lstCustomers.EndUpdate();

            for (int i = 0; i < lstCustomers.Items.Count; i++)
            {
                if (lstCustomers.Items[i] is CustomerListItemDto c && c.CustomerId == keep)
                {
                    lstCustomers.SelectedIndex = i;
                    break;
                }
            }
        }

        private void UpdateSelection()
        {
            lblError.Visible = false;
            btnRedeem.Enabled = CanAfford;

            if (_customer == null)
            {
                lblPoints.Text = "No customer selected.";
                lblPoints.ForeColor = FloraTheme.TextMuted;
            }
            else if (CanAfford)
            {
                lblPoints.Text = $"{_customer.FullName} has {_customer.LoyaltyPoints:N0} points " +
                                 $"{FloraTheme.Bullet} {_customer.LoyaltyPoints - _reward.PointsRequired:N0} left after redeeming.";
                lblPoints.ForeColor = FloraTheme.Success;
            }
            else
            {
                lblPoints.Text = $"{_customer.FullName} has {_customer.LoyaltyPoints:N0} points; " +
                                 $"this reward needs {_reward.PointsRequired:N0}.";
                lblPoints.ForeColor = FloraTheme.Danger;
            }
        }

        private async void BtnRedeem_Click(object? sender, EventArgs e)
        {
            if (_customer == null || !CanAfford)
                return;

            var confirm = MessageBox.Show(this,
                $"Redeem \"{_reward.Name}\" for {_customer.FullName}?\n\n" +
                $"{_reward.PointsRequired:N0} points will be taken from their balance.",
                "Redeem reward", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            btnRedeem.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.ClaimAsync(_reward.LoyaltyRewardId, _customer.CustomerId);

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                MessageBox.Show(this,
                    $"\"{_reward.Name}\" was redeemed for {_customer.FullName}. Hand it over at the counter.",
                    "Reward redeemed", MessageBoxButtons.OK, MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
            }
            finally
            {
                btnRedeem.Enabled = CanAfford;
                UseWaitCursor = false;
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }

        private void LstCustomers_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstCustomers.Items.Count)
                return;

            if (lstCustomers.Items[e.Index] is not CustomerListItemDto c)
                return;

            var g = e.Graphics;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool affordable = c.LoyaltyPoints >= _reward.PointsRequired;

            using (var back = new SolidBrush(Color.White))
                g.FillRectangle(back, e.Bounds);

            g.SmoothingMode = SmoothingMode.AntiAlias;

            var card = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 3, e.Bounds.Width - 3, e.Bounds.Height - 7);

            using (var path = FloraTheme.RoundedRect(card, 10))
            using (var fill = new SolidBrush(selected ? Color.FromArgb(245, 240, 255) : Color.White))
            using (var pen = new Pen(selected ? FloraTheme.Primary : FloraTheme.Border, selected ? 1.6f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var avatar = new Rectangle(card.X + 12, card.Y + (card.Height - 34) / 2, 34, 34);

            using (var brush = new SolidBrush(FloraTheme.SoftPurple))
                g.FillEllipse(brush, avatar);

            TextRenderer.DrawText(
                g, c.Initials, FloraTheme.CachedBold(8.5F), avatar, FloraTheme.Primary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            const TextFormatFlags flags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            int tx = avatar.Right + 12;

            TextRenderer.DrawText(
                g, c.FullName, FloraTheme.CachedBold(9.5F),
                new Rectangle(tx, card.Y + 6, card.Right - tx - 10, 20),
                FloraTheme.TextDark, flags);

            TextRenderer.DrawText(
                g, $"{(string.IsNullOrWhiteSpace(c.ContactNumber) ? FloraTheme.Dash : c.ContactNumber)}  {FloraTheme.Bullet}  {c.LoyaltyPoints:N0} pts",
                FloraTheme.CachedRegular(8.5F),
                new Rectangle(tx, card.Y + 27, card.Right - tx - 10, 18),
                affordable ? FloraTheme.TextMuted : FloraTheme.Danger, flags);
        }
    }
}
