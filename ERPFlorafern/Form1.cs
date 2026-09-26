using System.Windows.Forms;

namespace CRMFlorafern
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            // Add navigation buttons to open CRM forms
            var btnDashboard = new Button { Text = "Dashboard", Left = 10, Top = 10, Width = 120 };
            btnDashboard.Click += (s, e) => { var f = new DashboardForm(); f.Show(); };
            var btnCustomers = new Button { Text = "Customers", Left = 140, Top = 10, Width = 120 };
            btnCustomers.Click += (s, e) => { var f = new CustomersForm(); f.Show(); };
            this.Controls.Add(btnDashboard);
            this.Controls.Add(btnCustomers);
        }
    }
}
