using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>Add / Edit a product: code, name and unit price.</summary>
    public class ProductEditForm : Form
    {
        private readonly ProductService _service;
        private readonly ProductDto? _existing;

        private readonly RoundedTextBox txtCode = new();
        private readonly RoundedTextBox txtName = new();
        private readonly RoundedTextBox txtPrice = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();
        private readonly Label lblError = new();

        public ProductEditForm(ProductService service, ProductDto? existing = null)
        {
            _service = service;
            _existing = existing;

            BuildUi();

            if (existing != null)
            {
                txtCode.Text = existing.ProductCode;
                txtName.Text = existing.ProductName;
                txtPrice.Text = existing.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture);
            }
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = _existing == null ? "Add Product" : "Edit Product";
            Icon = Branding.AppIcon;
            ClientSize = new Size(460, 350);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _existing == null ? "New Product" : "Edit Product",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            AddField("Product Code", txtCode, 60);
            txtCode.PlaceholderText = "e.g. BQ-ROSE12";
            txtCode.MaxLength = 50;

            AddField("Product Name", txtName, 128);
            txtName.PlaceholderText = "e.g. Premium Rose Bouquet (12 stems)";
            txtName.MaxLength = 200;

            AddField("Unit Price (₱)", txtPrice, 196);
            txtPrice.PlaceholderText = "e.g. 1200";
            txtPrice.MaxLength = 12;

            if (_existing != null)
            {
                Controls.Add(new Label
                {
                    Text = "A new price applies to new sales only; past sales keep their price.",
                    ForeColor = FloraTheme.TextMuted,
                    Font = FloraTheme.Regular(8F),
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(24, 250)
                });
            }

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(412, 22);
            lblError.Location = new Point(24, 270);
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 296);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnSave.Text = "Save Product";
            btnSave.Size = new Size(150, 40);
            btnSave.Location = new Point(ClientSize.Width - 24 - 150, 296);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            Controls.Add(btnCancel);
            Controls.Add(btnSave);

            ResumeLayout(false);
            PerformLayout();
        }

        private void AddField(string label, RoundedTextBox box, int y)
        {
            Controls.Add(new Label
            {
                Text = label,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, y)
            });

            box.Location = new Point(24, y + 20);
            box.Width = 412;
            Controls.Add(box);
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            string priceText = txtPrice.Text.Trim().Replace(",", string.Empty).Replace("₱", string.Empty);

            if (!decimal.TryParse(priceText, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal price) || price < 0)
            {
                ShowError("Please enter a valid price, e.g. 1200 or 1200.50.");
                return;
            }

            var request = new SaveProductRequest
            {
                ProductCode = txtCode.Text.Trim(),
                ProductName = txtName.Text.Trim(),
                UnitPrice = price
            };

            btnSave.Enabled = false;
            UseWaitCursor = true;

            try
            {
                var result = _existing == null
                    ? await _service.CreateAsync(request)
                    : await _service.UpdateAsync(_existing.ProductId, request);

                if (!result.Success)
                {
                    ShowError(result.Message);
                    return;
                }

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
