using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Shows one retention action in detail: why it is recommended (basis), what to do,
    /// a ready-to-use message and the list of customers to contact.
    /// Place in: CRMFlorafern.winforms/Forms/ActionDetailForm.cs
    /// </summary>
    public class ActionDetailForm : Form
    {
        private readonly RetentionActionDto _action;

        public ActionDetailForm(RetentionActionDto action)
        {
            _action = action;
            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Retention Action - " + _action.Title;
            Icon = Branding.AppIcon;
            ClientSize = new Size(980, 690);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            // ---------------- title ----------------

            var lblTitle = new Label
            {
                Text = _action.Title,
                Font = FloraTheme.Heading(17F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            };

            int titleWidth = TextRenderer.MeasureText(_action.Title, lblTitle.Font).Width;

            var pill = new PillLabel { Location = new Point(24 + titleWidth + 16, 24), Height = 22 };
            (Color fill, Color fore) = _action.Priority switch
            {
                "High" => (Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28)),
                "Medium" => (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9)),
                _ => (FloraTheme.NeutralSoft, FloraTheme.NeutralText)
            };
            pill.SetPill(_action.Priority.ToUpperInvariant() + " PRIORITY", fill, fore);

            Controls.Add(lblTitle);
            Controls.Add(pill);

            // ---------------- basis + recommendation card ----------------

            var infoCard = new CardPanel
            {
                Location = new Point(24, 64),
                Size = new Size(932, 176)
            };

            infoCard.Controls.Add(Caption("BASIS  (why this action is recommended)", FloraTheme.TextMuted, 20, 14));
            infoCard.Controls.Add(Body(_action.Basis, 20, 32, 892, 62));
            infoCard.Controls.Add(Caption("RECOMMENDED ACTION", FloraTheme.Primary, 20, 100));
            infoCard.Controls.Add(Body(_action.Recommendation, 20, 118, 892, 48));

            Controls.Add(infoCard);

            // ---------------- suggested message ----------------

            var msgCard = new CardPanel
            {
                Location = new Point(24, 254),
                Size = new Size(932, 112)
            };

            msgCard.Controls.Add(Caption("SUGGESTED MESSAGE  (replace {FirstName} with the customer's first name)", FloraTheme.TextMuted, 20, 12));

            var txtMessage = new RoundedTextBox
            {
                Multiline = true,
                ReadOnly = true,
                Location = new Point(20, 34),
                Size = new Size(712, 64),
                Text = _action.SuggestedMessage
            };

            var btnCopy = new RoundedButton
            {
                Text = "Copy message",
                Location = new Point(748, 44),
                Size = new Size(164, 42)
            };
            FloraTheme.StylePrimary(btnCopy);
            btnCopy.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(_action.SuggestedMessage);
                    btnCopy.Text = "Copied!";
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    MessageBox.Show(this, "The clipboard is busy. Please try again.", "Copy message");
                }
            };

            msgCard.Controls.Add(txtMessage);
            msgCard.Controls.Add(btnCopy);
            Controls.Add(msgCard);

            // ---------------- customers grid ----------------

            var gridCard = new CardPanel
            {
                Location = new Point(24, 380),
                Size = new Size(932, 240),
                Padding = new Padding(1, 44, 1, 8)
            };

            gridCard.Controls.Add(new Label
            {
                Text = $"Customers to contact  ({_action.TargetCount}" +
                       (_action.Customers.Count < _action.TargetCount ? $", showing the first {_action.Customers.Count}" : string.Empty) + ")",
                Font = FloraTheme.Heading(11.5F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 12)
            });

            var grid = new DataGridView();
            FloraTheme.StyleGrid(grid);
            grid.Dock = DockStyle.Fill;
            grid.AutoGenerateColumns = false;
            grid.ColumnHeadersHeight = 32;
            grid.RowTemplate.Height = 32;

            grid.Columns.Add(Col("colName", "CUSTOMER", 22, DataGridViewContentAlignment.MiddleLeft));
            grid.Columns.Add(Col("colContact", "CONTACT", 14, DataGridViewContentAlignment.MiddleLeft));
            grid.Columns.Add(Col("colDays", "DAYS SINCE LAST ORDER", 14, DataGridViewContentAlignment.MiddleRight));
            grid.Columns.Add(Col("colOrders", "ORDERS", 8, DataGridViewContentAlignment.MiddleRight));
            grid.Columns.Add(Col("colSpent", "TOTAL SPENT", 12, DataGridViewContentAlignment.MiddleRight));
            grid.Columns.Add(Col("colNote", "WHY THIS CUSTOMER", 40, DataGridViewContentAlignment.MiddleLeft));

            foreach (var c in _action.Customers)
            {
                grid.Rows.Add(
                    c.Name,
                    string.IsNullOrWhiteSpace(c.Contact) ? FloraTheme.Dash : c.Contact,
                    c.DaysSinceLastPurchase.HasValue ? c.DaysSinceLastPurchase.Value.ToString() : FloraTheme.Dash,
                    c.Purchases,
                    FloraTheme.Money(c.TotalSpent),
                    c.Note);
            }

            grid.ClearSelection();
            gridCard.Controls.Add(grid);
            Controls.Add(gridCard);

            // ---------------- close ----------------

            var btnClose = new RoundedButton
            {
                Text = "Close",
                Size = new Size(120, 40),
                Location = new Point(956 - 120, 634)
            };
            FloraTheme.StyleSecondary(btnClose);
            btnClose.DialogResult = DialogResult.Cancel;
            CancelButton = btnClose;
            Controls.Add(btnClose);

            ResumeLayout(false);
            PerformLayout();
        }

        private static Label Caption(string text, Color color, int x, int y) => new()
        {
            Text = text,
            Font = FloraTheme.Bold(7.5F),
            ForeColor = color,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y)
        };

        private static Label Body(string text, int x, int y, int w, int h) => new()
        {
            Text = text,
            Font = FloraTheme.Regular(9.5F),
            ForeColor = FloraTheme.TextDark,
            AutoSize = false,
            UseMnemonic = false,
            Size = new Size(w, h),
            Location = new Point(x, y)
        };

        private static DataGridViewTextBoxColumn Col(
            string name, string header, float weight, DataGridViewContentAlignment align)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                MinimumWidth = 60,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
            };

            col.DefaultCellStyle.Alignment = align;
            col.HeaderCell.Style.Alignment = align;

            return col;
        }
    }
}
