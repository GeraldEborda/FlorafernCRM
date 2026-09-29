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
    /// Void a sale (Owner/Manager): asks for the reason and explains what is reversed.
    /// Place in: CRMFlorafern.winforms/Forms/VoidSaleForm.cs
    /// </summary>
    public class VoidSaleForm : Form
    {
        private readonly SalesService _service;
        private readonly SaleListItemDto _sale;

        private readonly RoundedTextBox txtReason = new();
        private readonly RoundedButton btnVoid = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public VoidSaleForm(SalesService service, SaleListItemDto sale)
        {
            _service = service;
            _sale = sale;

            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Void Sale";
            Icon = Branding.AppIcon;
            ClientSize = new Size(460, 380);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = $"Void {_sale.Reference}",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            string points = _sale.Discount > 0m
                ? $"The {_sale.PointsEarned:N0} points it earned are taken back and the {_sale.Discount:N0} points it used are given back."
                : $"The {_sale.PointsEarned:N0} points it earned are taken back.";

            string balance = _sale.RemainingBalance > 0m
                ? $" The unpaid {FloraTheme.Money(_sale.RemainingBalance)} is removed from the customer's balance."
                : string.Empty;

            string paid = _sale.AmountPaid > 0m ? " " + RefundNote(_sale.AmountPaid) : string.Empty;

            Controls.Add(new Label
            {
                Text = $"{FloraTheme.Money(_sale.TotalAmount)} to {_sale.CustomerName}. The sale stays in the list as Voided " +
                       $"but no longer counts in revenue, points or balances. {points}{balance}{paid}",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                UseMnemonic = false,
                Size = new Size(412, 96),
                Location = new Point(24, 56)
            });

            Controls.Add(new Label
            {
                Text = "Reason (required)",
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 160)
            });

            txtReason.Location = new Point(24, 180);
            txtReason.Width = 412;
            txtReason.Multiline = true;
            txtReason.Height = 80;
            txtReason.MaxLength = 200;
            txtReason.PlaceholderText = "e.g. Rang up the wrong customer";
            Controls.Add(txtReason);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(412, 34);
            lblError.Location = new Point(24, 270);
            lblError.UseMnemonic = false;
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 316);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnVoid.Text = "Void Sale";
            btnVoid.Size = new Size(150, 40);
            btnVoid.Location = new Point(ClientSize.Width - 24 - 150, 316);
            FloraTheme.StyleDanger(btnVoid);
            btnVoid.Click += BtnVoid_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnVoid);

            ResumeLayout(false);
            PerformLayout();
        }

        private async void BtnVoid_Click(object? sender, EventArgs e)
        {
            string reason = txtReason.Text.Trim();

            if (reason.Length == 0)
            {
                ShowError("Please give a reason for voiding the sale.");
                return;
            }

            btnVoid.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = await _service.VoidAsync(_sale.SalesTransactionId, reason);

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

                decimal paid = result.Data?.AmountPaid ?? _sale.AmountPaid;

                MessageBox.Show(this,
                    $"{_sale.Reference} was voided." + (paid > 0m ? "\n\n" + RefundNote(paid) : string.Empty),
                    "Sale voided", MessageBoxButtons.OK,
                    paid > 0m ? MessageBoxIcon.Warning : MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
            }
            finally
            {
                btnVoid.Enabled = true;
                UseWaitCursor = false;
            }
        }

        /// <summary>Money already paid (at the counter or through Credit & Balances) is not refunded by voiding.</summary>
        private static string RefundNote(decimal paid) =>
            $"{FloraTheme.Money(paid)} was already paid on this sale. Refund it to the customer outside the system.";

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
