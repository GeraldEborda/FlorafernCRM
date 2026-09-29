using System;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Add or edit one of a customer's occasions (Birthday, Anniversary or Other) in Customer Edit.
    /// Nothing is saved here: the occasion is saved with the customer.
    /// Place in: CRMFlorafern.winforms/Forms/OccasionEditForm.cs
    /// </summary>
    public class OccasionEditForm : Form
    {
        public static readonly string[] Types = { "Birthday", "Anniversary", "Other" };

        private readonly ComboBox cmbType = new();
        private readonly RoundedTextBox txtPerson = new();
        private readonly DateTimePicker dtpDate = new();
        private readonly CheckBox chkRemind = new();
        private readonly Label lblPersonHint = new();
        private readonly Label lblError = new();
        private readonly RoundedButton btnOk = new();
        private readonly RoundedButton btnCancel = new();

        /// <summary>The occasion as entered (valid when DialogResult is OK). OccasionId is kept when editing.</summary>
        public OccasionDto Result { get; private set; } = new();

        private readonly int _occasionId;

        public OccasionEditForm(OccasionDto? existing = null)
        {
            _occasionId = existing?.OccasionId ?? 0;

            BuildUi();

            cmbType.Items.AddRange(Types);
            cmbType.SelectedItem = Array.Find(Types, t => string.Equals(t, existing?.OccasionType, StringComparison.OrdinalIgnoreCase))
                                   ?? "Birthday";

            txtPerson.Text = existing?.PersonAssociated ?? string.Empty;
            chkRemind.Checked = existing?.ReminderEnabled ?? true;

            if (existing != null)
            {
                DateTime date = existing.OccasionDate;
                if (date < dtpDate.MinDate) date = dtpDate.MinDate;
                if (date > dtpDate.MaxDate) date = dtpDate.MaxDate;
                dtpDate.Value = date;
            }

            UpdatePersonHint();
        }

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Occasion";
            Icon = Branding.AppIcon;
            ClientSize = new Size(420, 330);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            Controls.Add(new Label
            {
                Text = _occasionId == 0 ? "Add Occasion" : "Edit Occasion",
                Font = FloraTheme.Heading(15F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(24, 18)
            });

            Caption("Type", 24, 60);
            cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbType.FlatStyle = FlatStyle.Flat;
            cmbType.Font = FloraTheme.Regular(10F);
            cmbType.Location = new Point(24, 80);
            cmbType.Width = 170;
            cmbType.SelectedIndexChanged += (_, _) => UpdatePersonHint();
            Controls.Add(cmbType);

            Caption("Date", 214, 60);
            dtpDate.Format = DateTimePickerFormat.Short;
            dtpDate.Font = FloraTheme.Regular(10F);
            dtpDate.Location = new Point(214, 80);
            dtpDate.Width = 182;
            Controls.Add(dtpDate);

            Caption("Person", 24, 124);
            txtPerson.Location = new Point(24, 144);
            txtPerson.Width = 372;
            txtPerson.MaxLength = 150;
            txtPerson.Font = FloraTheme.Regular(10F);
            Controls.Add(txtPerson);

            lblPersonHint.ForeColor = FloraTheme.TextMuted;
            lblPersonHint.Font = FloraTheme.Regular(8F);
            lblPersonHint.AutoSize = false;
            lblPersonHint.Size = new Size(372, 18);
            lblPersonHint.Location = new Point(24, 180);
            lblPersonHint.UseMnemonic = false;
            Controls.Add(lblPersonHint);

            chkRemind.Text = "Send reminder";
            chkRemind.AutoSize = true;
            chkRemind.Location = new Point(24, 206);
            Controls.Add(chkRemind);

            lblError.ForeColor = FloraTheme.Danger;
            lblError.AutoSize = false;
            lblError.Size = new Size(372, 30);
            lblError.Location = new Point(24, 234);
            lblError.UseMnemonic = false;
            lblError.Visible = false;
            Controls.Add(lblError);

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 40);
            btnCancel.Location = new Point(24, 272);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;

            btnOk.Text = "OK";
            btnOk.Size = new Size(120, 40);
            btnOk.Location = new Point(ClientSize.Width - 24 - 120, 272);
            FloraTheme.StylePrimary(btnOk);
            btnOk.Click += BtnOk_Click;
            AcceptButton = btnOk;

            Controls.Add(btnCancel);
            Controls.Add(btnOk);

            ResumeLayout(false);
            PerformLayout();
        }

        private void Caption(string text, int x, int y) =>
            Controls.Add(new Label
            {
                Text = text,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });

        private string SelectedType => cmbType.SelectedItem?.ToString() ?? "Birthday";

        private void UpdatePersonHint()
        {
            (lblPersonHint.Text, txtPerson.PlaceholderText) = SelectedType switch
            {
                "Anniversary" => ("Optional, e.g. the couple.", "e.g. Maria & Roberto"),
                "Other" => ("Required: whose occasion it is, and what.", "e.g. Ana - graduation"),
                _ => ("Optional; leave empty for the customer's own birthday.", "Customer name")
            };
        }

        private void BtnOk_Click(object? sender, EventArgs e)
        {
            string person = txtPerson.Text.Trim();

            if (SelectedType == "Other" && person.Length == 0)
            {
                lblError.Text = "Please enter the person for an \"Other\" occasion.";
                lblError.Visible = true;
                txtPerson.Focus();
                return;
            }

            Result = new OccasionDto
            {
                OccasionId = _occasionId,
                OccasionType = SelectedType,
                PersonAssociated = person.Length > 0 ? person : null,
                OccasionDate = dtpDate.Value.Date,
                ReminderEnabled = chkRemind.Checked
            };

            DialogResult = DialogResult.OK;
        }
    }
}
