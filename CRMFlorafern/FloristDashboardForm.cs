using System;
using System.Drawing;
using System.Windows.Forms;

namespace CRMFlorafern
{
    public class FloristDashboardForm : Form
    {
        private Button btnCustomers;
        private Button btnSales;

        public FloristDashboardForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = "Florafern CRM - Florist Dashboard";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1100, 700);
            BackColor = Color.FromArgb(247, 234, 247);

            Label lblTitle = new Label
            {
                Text = "Florist Dashboard",
                Font = new Font("Segoe UI", 24F, FontStyle.Bold),
                ForeColor = Color.FromArgb(87, 23, 85),
                Location = new Point(40, 35),
                AutoSize = true
            };

            Label lblSubtitle = new Label
            {
                Text = "Welcome to Florafern CRM",
                Font = new Font("Segoe UI", 11F),
                ForeColor = Color.FromArgb(146, 95, 145),
                Location = new Point(50, 80),
                AutoSize = true
            };

            btnCustomers = new Button
            {
                Text = "Customers",
                Location = new Point(40, 140),
                Size = new Size(180, 50),
                BackColor = Color.FromArgb(128, 32, 125),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold)
            };

            btnCustomers.FlatAppearance.BorderSize = 0;
            btnCustomers.Click += BtnCustomers_Click;

            btnSales = new Button
            {
                Text = "Sales",
                Location = new Point(240, 140),
                Size = new Size(180, 50),
                BackColor = Color.FromArgb(128, 32, 125),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold)
            };

            btnSales.FlatAppearance.BorderSize = 0;
            btnSales.Click += BtnSales_Click;

            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(btnCustomers);
            Controls.Add(btnSales);
        }

        private void BtnCustomers_Click(object? sender, EventArgs e)
        {
            CustomersForm customersForm = new CustomersForm();
            customersForm.ShowDialog();
        }

        private void BtnSales_Click(object? sender, EventArgs e)
        {
            SalesForm salesForm = new SalesForm();
            salesForm.ShowDialog();
        }
    }
}