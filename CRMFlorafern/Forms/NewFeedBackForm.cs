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
    /// Log a new Inquiry, Complaint, or Feedback entry. It can be linked to an existing customer (search by
    /// name or number: fills the contact details and sends CustomerId); walk-ins just type a name.
    /// </summary>
    public class NewFeedbackForm : Form
    {
        private const int MaxMatches = 6;

        private readonly FeedbackService _service;
        private readonly CustomerService _customerService;

        private List<CustomerListItemDto> _customers = new();
        private CustomerListItemDto? _linked;

        private readonly ChipPicker chipType = new(new[] { "Inquiry", "Complaint", "Feedback" }, 512);
        private readonly RoundedTextBox txtCustomerSearch = new();
        private readonly ListBox lstMatches = new();
        private readonly Panel pnlLinked = new();
        private readonly Label lblLinked = new();
        private readonly Label btnUnlink = new();
        private readonly RoundedTextBox txtContactName = new();
        private readonly RoundedTextBox txtContactNumber = new();
        private readonly RoundedTextBox txtSubject = new();
        private readonly RoundedTextBox txtMessage = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public NewFeedbackForm(FeedbackService service, CustomerService customerService)
        {
            _service = service;
            _customerService = customerService;
            BuildUi();

            Load += async (_, _) => await LoadCustomersAsync();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Log Inquiry / Complaint / Feedback";
            Icon = Branding.AppIcon;
            ClientSize = new Size(560, 596);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = "New Entry",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            AddLabel("Type", 24, 56);
            chipType.SingleSelect = true;   // exactly one type (before SelectValue, which respects it)
            chipType.SelectValue("Inquiry");
            chipType.Location = new Point(24, 76);
            Controls.Add(chipType);

            // ---- optional link to an existing customer ----

            AddLabel("Customer (optional)", 24, 118);

            txtCustomerSearch.Icon = IconKind.Search;
            txtCustomerSearch.Location = new Point(24, 138);
            txtCustomerSearch.Width = 512;
            txtCustomerSearch.PlaceholderText = "Loading customers" + FloraTheme.Ellipsis;
            txtCustomerSearch.Enabled = false;
            txtCustomerSearch.TextChanged += (_, _) => UpdateMatches();
            txtCustomerSearch.KeyDown += TxtCustomerSearch_KeyDown;
            txtCustomerSearch.Leave += (_, _) => BeginInvoke(HideMatchesUnlessFocused);
            Controls.Add(txtCustomerSearch);

            pnlLinked.Location = new Point(24, 138);
            pnlLinked.Size = new Size(512, 38);
            pnlLinked.BackColor = FloraTheme.SoftPurple;
            pnlLinked.Visible = false;

            lblLinked.AutoSize = false;
            lblLinked.Location = new Point(12, 0);
            lblLinked.Size = new Size(460, 38);
            lblLinked.TextAlign = ContentAlignment.MiddleLeft;
            lblLinked.ForeColor = FloraTheme.PrimaryDark;
            lblLinked.Font = FloraTheme.Bold(9F);
            lblLinked.UseMnemonic = false;
            pnlLinked.Controls.Add(lblLinked);

            btnUnlink.Text = "×";   // ×
            btnUnlink.Font = FloraTheme.Bold(13F);
            btnUnlink.ForeColor = FloraTheme.PrimaryDark;
            btnUnlink.AutoSize = false;
            btnUnlink.TextAlign = ContentAlignment.MiddleCenter;
            btnUnlink.Size = new Size(34, 38);
            btnUnlink.Location = new Point(512 - 36, 0);
            btnUnlink.Cursor = Cursors.Hand;
            btnUnlink.Click += (_, _) => Unlink();
            new ToolTip().SetToolTip(btnUnlink, "Remove the link to this customer");
            pnlLinked.Controls.Add(btnUnlink);
            Controls.Add(pnlLinked);

            lstMatches.Location = new Point(24, 178);
            lstMatches.Width = 512;
            lstMatches.BorderStyle = BorderStyle.FixedSingle;
            lstMatches.DrawMode = DrawMode.OwnerDrawFixed;
            lstMatches.ItemHeight = 34;
            lstMatches.IntegralHeight = false;
            lstMatches.Visible = false;
            lstMatches.DrawItem += LstMatches_DrawItem;
            lstMatches.MouseClick += (_, _) => PickSelected();
            lstMatches.KeyDown += LstMatches_KeyDown;
            lstMatches.Leave += (_, _) => BeginInvoke(HideMatchesUnlessFocused);
            Controls.Add(lstMatches);

            // ---- contact ----

            AddLabel("Contact Name *", 24, 190);
            txtContactName.Location = new Point(24, 210);
            txtContactName.Width = 246;
            txtContactName.PlaceholderText = "Customer or caller's name";
            txtContactName.MaxLength = 150;
            Controls.Add(txtContactName);

            AddLabel("Contact Number", 290, 190);
            txtContactNumber.Location = new Point(290, 210);
            txtContactNumber.Width = 246;
            txtContactNumber.PlaceholderText = "Optional";
            txtContactNumber.MaxLength = 30;
            Controls.Add(txtContactNumber);

            AddLabel("Subject *", 24, 262);
            txtSubject.Location = new Point(24, 282);
            txtSubject.Width = 512;
            txtSubject.PlaceholderText = "Short summary";
            txtSubject.MaxLength = 150;
            Controls.Add(txtSubject);

            AddLabel("Message *", 24, 334);
            txtMessage.Multiline = true;
            txtMessage.Location = new Point(24, 354);
            txtMessage.Size = new Size(512, 130);
            txtMessage.MaxLength = 1000;
            txtMessage.PlaceholderText = "Details of the inquiry, complaint, or feedback.";
            Controls.Add(txtMessage);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(512, 32);
            lblError.Location = new Point(24, 490);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 42);
            btnCancel.Location = new Point(24, 530);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save Entry";
            btnSave.Size = new Size(150, 42);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 530);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            // The suggestions drop down over the fields below.
            lstMatches.BringToFront();

            ResumeLayout(false);
            PerformLayout();
        }

        private void AddLabel(string text, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = text,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });
        }

        // =========================================================
        // CUSTOMER LOOKUP
        // =========================================================

        private async System.Threading.Tasks.Task LoadCustomersAsync()
        {
            var result = await _customerService.GetAllAsync();

            if (this.IsGone())
                return;

            if (!result.Success || result.Data == null)
            {
                // Not needed to save: the entry can still be logged with a typed contact.
                txtCustomerSearch.PlaceholderText = "Customer list unavailable " + FloraTheme.Dash + " type the contact below";
                return;
            }

            _customers = result.Data
                .Where(c => c.IsActive)
                .OrderBy(c => c.FullName)
                .ToList();

            txtCustomerSearch.PlaceholderText = "Search a customer by name or number" + FloraTheme.Ellipsis;
            txtCustomerSearch.Enabled = true;

            // Start in the search box, unless the user already began typing a walk-in's name.
            if (txtContactName.Text.Length == 0 && txtContactName.ContainsFocus)
                txtCustomerSearch.Focus();
        }

        private void UpdateMatches()
        {
            string term = txtCustomerSearch.Text.Trim();

            if (term.Length == 0 || _linked != null)
            {
                lstMatches.Visible = false;
                return;
            }

            string digits = new(term.Where(char.IsDigit).ToArray());

            var matches = _customers
                .Where(c =>
                    c.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (digits.Length >= 3 && new string(c.ContactNumber.Where(char.IsDigit).ToArray()).Contains(digits)))
                .Take(MaxMatches)
                .ToList();

            lstMatches.BeginUpdate();
            lstMatches.Items.Clear();
            foreach (var c in matches)
                lstMatches.Items.Add(c);
            lstMatches.EndUpdate();

            lstMatches.Height = Math.Max(1, matches.Count) * lstMatches.ItemHeight + 2;
            lstMatches.Visible = matches.Count > 0;
        }

        private void HideMatchesUnlessFocused()
        {
            if (this.IsGone() || lstMatches.Focused || txtCustomerSearch.ContainsFocus)
                return;

            lstMatches.Visible = false;
        }

        private void TxtCustomerSearch_KeyDown(object? sender, KeyEventArgs e)
        {
            if (!lstMatches.Visible)
                return;

            switch (e.KeyCode)
            {
                case Keys.Down:
                    lstMatches.Focus();
                    lstMatches.SelectedIndex = 0;
                    e.Handled = e.SuppressKeyPress = true;
                    break;

                case Keys.Enter:
                    if (lstMatches.Items.Count > 0)
                    {
                        lstMatches.SelectedIndex = 0;
                        PickSelected();
                    }
                    e.Handled = e.SuppressKeyPress = true;
                    break;

                case Keys.Escape:
                    lstMatches.Visible = false;
                    e.Handled = e.SuppressKeyPress = true;
                    break;
            }
        }

        private void LstMatches_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                PickSelected();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                lstMatches.Visible = false;
                txtCustomerSearch.Focus();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up && lstMatches.SelectedIndex <= 0)
            {
                txtCustomerSearch.Focus();
                e.Handled = true;
            }
        }

        private void PickSelected()
        {
            if (lstMatches.SelectedItem is not CustomerListItemDto c)
                return;

            _linked = c;
            lstMatches.Visible = false;

            // The contact comes from the customer record while linked; remove the link (×) to type another.
            txtContactName.Text = c.FullName;
            txtContactNumber.Text = c.ContactNumber;
            txtContactName.ReadOnly = true;
            txtContactNumber.ReadOnly = true;

            lblLinked.Text = $"Linked to {c.FullName}" +
                             (string.IsNullOrWhiteSpace(c.ContactNumber) ? "" : $"  {FloraTheme.Bullet}  {c.ContactNumber}");
            txtCustomerSearch.Visible = false;
            pnlLinked.Visible = true;

            txtSubject.Focus();
        }

        private void Unlink()
        {
            _linked = null;

            txtContactName.ReadOnly = false;
            txtContactNumber.ReadOnly = false;
            txtContactName.Clear();
            txtContactNumber.Clear();

            pnlLinked.Visible = false;
            txtCustomerSearch.Clear();
            txtCustomerSearch.Visible = true;
            txtCustomerSearch.Focus();
        }

        private void LstMatches_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || lstMatches.Items[e.Index] is not CustomerListItemDto c)
                return;

            bool selected = (e.State & DrawItemState.Selected) != 0;

            using (var back = new SolidBrush(selected ? FloraTheme.SoftPurple : Color.White))
                e.Graphics.FillRectangle(back, e.Bounds);

            const TextFormatFlags flags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            var name = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, 300, e.Bounds.Height);
            var number = new Rectangle(e.Bounds.X + 320, e.Bounds.Y, e.Bounds.Width - 332, e.Bounds.Height);

            TextRenderer.DrawText(e.Graphics, c.FullName, FloraTheme.CachedBold(9F), name, FloraTheme.TextDark, flags);
            TextRenderer.DrawText(
                e.Graphics, string.IsNullOrWhiteSpace(c.ContactNumber) ? FloraTheme.Dash : c.ContactNumber,
                FloraTheme.CachedRegular(8.5F), number, FloraTheme.TextMuted, flags);
        }

        // =========================================================
        // SAVE
        // =========================================================

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            string type = chipType.SelectedValue;
            string contactName = txtContactName.Text.Trim();
            string subject = txtSubject.Text.Trim();
            string message = txtMessage.Text.Trim();

            if (type.Length == 0)
            {
                ShowError("Please choose a type.");
                return;
            }

            if (contactName.Length == 0)
            {
                ShowError(txtCustomerSearch.Text.Trim().Length > 0
                    ? "Pick the customer from the list, or type the contact name for a walk-in."
                    : "Contact name is required.");
                return;
            }

            if (subject.Length == 0)
            {
                ShowError("Subject is required.");
                return;
            }

            if (message.Length == 0)
            {
                ShowError("Message is required.");
                return;
            }

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.CreateAsync(new CreateFeedbackRequest
                {
                    Type = type,
                    CustomerId = _linked?.CustomerId,
                    ContactName = contactName,
                    ContactNumber = txtContactNumber.Text.Trim(),
                    Subject = subject,
                    Message = message
                });

                if (this.IsGone())
                    return;

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                DialogResult = DialogResult.OK;
            }
            finally
            {
                if (!this.IsGone())
                {
                    btnSave.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
