using System;
using System.Drawing;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows.Forms;
using CRMFlorafern.domain.Entities;

namespace CRMFlorafern
{
    public class ProductEditForm : Form
    {
        private readonly TextBox txtProductCode =
            new TextBox();

        private readonly TextBox txtProductName =
            new TextBox();

        private readonly NumericUpDown numUnitPrice =
            new NumericUpDown();

        private readonly CheckBox chkActive =
            new CheckBox();

        private readonly Button btnSave =
            new Button();

        private readonly HttpClient _http =
            new HttpClient();

        private const string ApiUrl =
            "https://localhost:7044/api/products";

        public ProductEditForm()
        {
            InitializeComponent();
        }

        private async void BtnSave_Click(
            object? sender,
            EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(
                txtProductCode.Text))
            {
                MessageBox.Show(
                    "Product code is required.",
                    "Validation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            if (string.IsNullOrWhiteSpace(
                txtProductName.Text))
            {
                MessageBox.Show(
                    "Product name is required.",
                    "Validation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            Product product = new Product
            {
                ProductCode =
                    txtProductCode.Text.Trim(),

                ProductName =
                    txtProductName.Text.Trim(),

                UnitPrice =
                    numUnitPrice.Value,

                IsActive =
                    chkActive.Checked
            };

            try
            {
                var response =
                    await _http.PostAsJsonAsync(
                        ApiUrl,
                        product);

                if (response.IsSuccessStatusCode)
                {
                    MessageBox.Show(
                        "Product saved successfully.",
                        "Success",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    DialogResult =
                        DialogResult.OK;

                    Close();
                }
                else
                {
                    string message =
                        await response.Content
                            .ReadAsStringAsync();

                    MessageBox.Show(
                        message,
                        "Unable to Save",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to connect to the CRM API.\n\n" +
                    ex.Message,
                    "Connection Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void InitializeComponent()
        {
            Text =
                "Florafern CRM - Add Product";

            StartPosition =
                FormStartPosition.CenterParent;

            Size =
                new Size(500, 450);

            BackColor =
                Color.FromArgb(247, 234, 247);

            Label lblTitle = new Label
            {
                Text = "Add Product",
                Font =
                    new Font(
                        "Segoe UI",
                        22F,
                        FontStyle.Bold),
                ForeColor =
                    Color.FromArgb(87, 23, 85),
                Location =
                    new Point(35, 30),
                AutoSize = true
            };

            Label lblCode = new Label
            {
                Text = "Product Code",
                Font =
                    new Font(
                        "Segoe UI",
                        10F,
                        FontStyle.Bold),
                Location =
                    new Point(35, 90),
                AutoSize = true
            };

            txtProductCode.Location =
                new Point(35, 115);

            txtProductCode.Size =
                new Size(410, 32);

            txtProductCode.Font =
                new Font("Segoe UI", 10F);

            Label lblName = new Label
            {
                Text = "Product Name",
                Font =
                    new Font(
                        "Segoe UI",
                        10F,
                        FontStyle.Bold),
                Location =
                    new Point(35, 160),
                AutoSize = true
            };

            txtProductName.Location =
                new Point(35, 185);

            txtProductName.Size =
                new Size(410, 32);

            txtProductName.Font =
                new Font("Segoe UI", 10F);

            Label lblPrice = new Label
            {
                Text = "Unit Price",
                Font =
                    new Font(
                        "Segoe UI",
                        10F,
                        FontStyle.Bold),
                Location =
                    new Point(35, 230),
                AutoSize = true
            };

            numUnitPrice.Location =
                new Point(35, 255);

            numUnitPrice.Size =
                new Size(200, 32);

            numUnitPrice.DecimalPlaces = 2;
            numUnitPrice.Minimum = 0;
            numUnitPrice.Maximum = 1000000;
            numUnitPrice.ThousandsSeparator = true;

            chkActive.Text =
                "Active Product";

            chkActive.Location =
                new Point(35, 305);

            chkActive.AutoSize = true;
            chkActive.Checked = true;

            chkActive.Font =
                new Font("Segoe UI", 10F);

            btnSave.Text =
                "Save Product";

            btnSave.Location =
                new Point(275, 335);

            btnSave.Size =
                new Size(170, 45);

            btnSave.BackColor =
                Color.FromArgb(128, 32, 125);

            btnSave.ForeColor =
                Color.White;

            btnSave.FlatStyle =
                FlatStyle.Flat;

            btnSave.Font =
                new Font(
                    "Segoe UI",
                    10F,
                    FontStyle.Bold);

            btnSave.FlatAppearance
                .BorderSize = 0;

            btnSave.Click +=
                BtnSave_Click;

            Button btnCancel = new Button
            {
                Text = "Cancel",
                Location =
                    new Point(180, 335),
                Size =
                    new Size(85, 45),
                BackColor =
                    Color.White,
                ForeColor =
                    Color.FromArgb(87, 23, 85),
                FlatStyle =
                    FlatStyle.Flat
            };

            btnCancel.Click +=
                (s, e) => Close();

            Controls.Add(lblTitle);
            Controls.Add(lblCode);
            Controls.Add(txtProductCode);
            Controls.Add(lblName);
            Controls.Add(txtProductName);
            Controls.Add(lblPrice);
            Controls.Add(numUnitPrice);
            Controls.Add(chkActive);
            Controls.Add(btnCancel);
            Controls.Add(btnSave);
        }
    }
}