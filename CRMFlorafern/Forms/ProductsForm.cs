using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.domain.Entities;

namespace CRMFlorafern
{
    public class ProductsForm : Form
    {
        private readonly DataGridView dgvProducts = new DataGridView();
        private readonly TextBox txtSearch = new TextBox();

        private readonly HttpClient _http = new HttpClient();

        private const string ApiUrl =
            "https://localhost:7044/api/products";

        private List<Product> _products = new List<Product>();

        public ProductsForm()
        {
            InitializeComponent();

            Load += ProductsForm_Load;
        }

        private async void ProductsForm_Load(
            object? sender,
            EventArgs e)
        {
            await LoadProductsAsync();
        }

        private async Task LoadProductsAsync()
        {
            try
            {
                var products =
                    await _http.GetFromJsonAsync<List<Product>>(ApiUrl);

                _products =
                    products ?? new List<Product>();

                DisplayProducts(_products);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load products.\n\n" +
                    "Make sure the CRM API is running.\n\n" +
                    ex.Message,
                    "Connection Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void DisplayProducts(
            List<Product> products)
        {
            dgvProducts.Rows.Clear();

            foreach (var product in products)
            {
                dgvProducts.Rows.Add(
                    product.ProductId,
                    product.ProductCode,
                    product.ProductName,
                    $"₱{product.UnitPrice:N2}",
                    product.IsActive
                        ? "Active"
                        : "Inactive",
                    product.CreatedAt
                        .ToLocalTime()
                        .ToString("MMM dd, yyyy")
                );
            }
        }

        private void TxtSearch_TextChanged(
            object? sender,
            EventArgs e)
        {
            string search =
                txtSearch.Text.Trim().ToLower();

            if (string.IsNullOrWhiteSpace(search))
            {
                DisplayProducts(_products);
                return;
            }

            var filtered =
                _products.FindAll(p =>
                    p.ProductCode
                        .ToLower()
                        .Contains(search)
                    ||
                    p.ProductName
                        .ToLower()
                        .Contains(search));

            DisplayProducts(filtered);
        }

        private async void BtnRefresh_Click(
            object? sender,
            EventArgs e)
        {
            await LoadProductsAsync();
        }

        private async void BtnAddProduct_Click(
            object? sender,
            EventArgs e)
        {
            using ProductEditForm form =
                new ProductEditForm();

            if (form.ShowDialog() == DialogResult.OK)
            {
                await LoadProductsAsync();
            }
        }

        private void BtnViewProduct_Click(
            object? sender,
            EventArgs e)
        {
            if (dgvProducts.SelectedRows.Count == 0)
            {
                MessageBox.Show(
                    "Please select a product first.",
                    "Product Required",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            string productName =
                dgvProducts
                    .SelectedRows[0]
                    .Cells["ProductName"]
                    .Value?
                    .ToString() ?? "";

            MessageBox.Show(
                $"Product: {productName}",
                "Product Details",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void InitializeComponent()
        {
            Text =
                "Florafern CRM - Products";

            StartPosition =
                FormStartPosition.CenterScreen;

            Size =
                new Size(1100, 700);

            BackColor =
                Color.FromArgb(247, 234, 247);

            Label lblTitle = new Label
            {
                Text = "Products",
                Font = new Font(
                    "Segoe UI",
                    24F,
                    FontStyle.Bold),
                ForeColor =
                    Color.FromArgb(87, 23, 85),
                Location =
                    new Point(35, 30),
                AutoSize = true
            };

            Label lblSubtitle = new Label
            {
                Text =
                    "Manage products used in Florafern sales transactions",
                Font =
                    new Font("Segoe UI", 10F),
                ForeColor =
                    Color.FromArgb(146, 95, 145),
                Location =
                    new Point(38, 75),
                AutoSize = true
            };

            txtSearch.Location =
                new Point(35, 120);

            txtSearch.Size =
                new Size(350, 32);

            txtSearch.Font =
                new Font("Segoe UI", 10F);

            txtSearch.PlaceholderText =
                "Search product...";

            txtSearch.TextChanged +=
                TxtSearch_TextChanged;

            Button btnAddProduct = new Button
            {
                Text = "+ Add Product",
                Location =
                    new Point(720, 118),
                Size =
                    new Size(150, 36),
                BackColor =
                    Color.FromArgb(128, 32, 125),
                ForeColor =
                    Color.White,
                FlatStyle =
                    FlatStyle.Flat,
                Font =
                    new Font(
                        "Segoe UI",
                        9F,
                        FontStyle.Bold)
            };

            btnAddProduct.FlatAppearance
                .BorderSize = 0;

            btnAddProduct.Click +=
                BtnAddProduct_Click;

            Button btnView = new Button
            {
                Text = "View",
                Location =
                    new Point(880, 118),
                Size =
                    new Size(80, 36),
                BackColor =
                    Color.White,
                ForeColor =
                    Color.FromArgb(87, 23, 85),
                FlatStyle =
                    FlatStyle.Flat,
                Font =
                    new Font(
                        "Segoe UI",
                        9F,
                        FontStyle.Bold)
            };

            btnView.Click +=
                BtnViewProduct_Click;

            Button btnRefresh = new Button
            {
                Text = "Refresh",
                Location =
                    new Point(970, 118),
                Size =
                    new Size(85, 36),
                BackColor =
                    Color.White,
                ForeColor =
                    Color.FromArgb(87, 23, 85),
                FlatStyle =
                    FlatStyle.Flat
            };

            btnRefresh.Click +=
                BtnRefresh_Click;

            dgvProducts.Location =
                new Point(35, 175);

            dgvProducts.Size =
                new Size(1020, 430);

            dgvProducts.BackgroundColor =
                Color.White;

            dgvProducts.BorderStyle =
                BorderStyle.None;

            dgvProducts.AllowUserToAddRows =
                false;

            dgvProducts.ReadOnly =
                true;

            dgvProducts.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            dgvProducts.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;

            dgvProducts.MultiSelect =
                false;

            dgvProducts.RowHeadersVisible =
                false;

            dgvProducts.AllowUserToResizeRows =
                false;

            dgvProducts.Columns.Add(
                "ProductId",
                "ID");

            dgvProducts.Columns.Add(
                "ProductCode",
                "Product Code");

            dgvProducts.Columns.Add(
                "ProductName",
                "Product Name");

            dgvProducts.Columns.Add(
                "UnitPrice",
                "Unit Price");

            dgvProducts.Columns.Add(
                "Status",
                "Status");

            dgvProducts.Columns.Add(
                "CreatedAt",
                "Created");

            dgvProducts.Columns["ProductId"]!
                .FillWeight = 40;

            dgvProducts.Columns["ProductCode"]!
                .FillWeight = 90;

            dgvProducts.Columns["ProductName"]!
                .FillWeight = 150;

            dgvProducts.Columns["UnitPrice"]!
                .FillWeight = 80;

            dgvProducts.Columns["Status"]!
                .FillWeight = 70;

            dgvProducts.Columns["CreatedAt"]!
                .FillWeight = 90;

            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(txtSearch);
            Controls.Add(btnAddProduct);
            Controls.Add(btnView);
            Controls.Add(btnRefresh);
            Controls.Add(dgvProducts);
        }
    }
}