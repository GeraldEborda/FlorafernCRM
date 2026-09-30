using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// "Record Payment" / "Settle Balance" dialog for one customer.
    /// </summary>
    public class RecordPaymentForm : Form
    {
        private readonly CreditService _service;
        private readonly CreditAccountDto _account;
        private readonly bool _settleMode;
        private readonly int? _branchId;

        private readonly RoundedTextBox txtAmount = new();
        private readonly ChipPicker chipMethod = new(new[] { "Cash", "GCash", "PayMaya", "Card" }, 372);   // as in New Sale
        private readonly RoundedTextBox txtNote = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        /// <summary>The receipt of the payment, once it has been saved (DialogResult.OK).</summary>
        public CreditReceiptDto? Receipt { get; private set; }

        /// <param name="branchId">Branch that receives the money (the header's branch picker); null = the user's own branch.</param>
        public RecordPaymentForm(CreditService service, CreditAccountDto account, bool settleMode, int? branchId)
        {
            _service = service;
            _account = account;
            _settleMode = settleMode;
            _branchId = branchId;

            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = _settleMode ? "Settle Balance" : "Record Payment";
            Icon = Branding.AppIcon;
            ClientSize = new Size(420, _settleMode ? 366 : 406);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _account.CustomerName,
                Font = FloraTheme.Bold(12F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 20)
            });

            Controls.Add(new Label
            {
                Text = $"Outstanding: {FloraTheme.Money(_account.Balance)}",
                ForeColor = FloraTheme.Warning,
                Font = FloraTheme.Bold(9.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 44)
            });

            int y = 78;

            if (!_settleMode)
            {
                Controls.Add(new Label
                {
                    Text = "Amount (" + FloraTheme.Peso + ")",
                    Font = FloraTheme.Bold(8.5F),
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(24, y)
                });

                txtAmount.Location = new Point(24, y + 20);
                txtAmount.Width = 372;
                txtAmount.PlaceholderText = "0.00";
                txtAmount.Text = _account.Balance.ToString("0.00");
                Controls.Add(txtAmount);

                y += 66;
            }
            else
            {
                Controls.Add(new Label
                {
                    Text = $"This will mark the full {FloraTheme.Money(_account.Balance)} as paid.",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(24, y)
                });

                y += 30;
            }

            Controls.Add(new Label
            {
                Text = "Payment method",
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, y)
            });

            chipMethod.SingleSelect = true;
            chipMethod.SelectValue("Cash");
            chipMethod.Location = new Point(24, y + 22);
            Controls.Add(chipMethod);

            y += 66;

            Controls.Add(new Label
            {
                Text = "Note (optional)",
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, y)
            });

            txtNote.Location = new Point(24, y + 20);
            txtNote.Width = 372;
            txtNote.PlaceholderText = "Reference number, remarks, etc.";
            txtNote.MaxLength = 300;
            Controls.Add(txtNote);

            y += 66;

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(372, 36);
            lblError.Location = new Point(24, y);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, ClientSize.Height - 60);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = _settleMode ? "Settle Balance" : "Record Payment";
            btnSave.Size = new Size(180, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 180, ClientSize.Height - 60);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            string? note = txtNote.Text.Trim();
            if (note.Length == 0) note = null;

            decimal amount = _account.Balance;

            if (!_settleMode)
            {
                if (!decimal.TryParse(txtAmount.Text.Trim(), out amount) || amount <= 0m)
                {
                    ShowError("Please enter a valid amount greater than zero.");
                    return;
                }

                if (amount > _account.Balance)
                {
                    ShowError("The amount cannot be more than the outstanding balance.");
                    return;
                }
            }

            string method = chipMethod.SelectedValue;
            if (string.IsNullOrEmpty(method))
            {
                ShowError("Please choose a payment method.");
                return;
            }

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = _settleMode
                    ? await _service.SettleAsync(_account.CustomerId, method, note, _branchId)
                    : await _service.PayAsync(_account.CustomerId, amount, method, note, _branchId);

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                Receipt = result.Data;
                DialogResult = DialogResult.OK;
            }
            finally
            {
                btnSave.Enabled = true;
                UseWaitCursor = false;
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
