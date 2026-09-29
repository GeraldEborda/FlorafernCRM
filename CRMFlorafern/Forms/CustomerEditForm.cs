using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.Mail;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Services;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// New Customer Registration / Edit Customer.
    /// One scrolling page with: Personal Information, Customer Preferences,
    /// Important Occasions and Consent (as in the prototype).
    /// The form saves through the API itself and stays open if the save fails,
    /// so the user never loses what they typed.
    /// </summary>
    public class CustomerEditForm : Form
    {
        private static readonly string[] FlowerOptions =
        {
            "Roses", "Peonies", "Tulips", "Orchids", "Sunflowers",
            "Hydrangeas", "Lilies", "Carnations", "Mixed Flowers", "Gerbera"
        };

        private static readonly string[] ColorOptions =
        {
            "Red", "Pink", "White", "Yellow", "Purple",
            "Blue", "Orange", "Lavender", "Cream", "Mixed"
        };

        private static readonly string[] ArrangementOptions =
        {
            "Bouquets", "Vase Arrangements", "Centerpieces", "Gift Boxes",
            "Wreaths", "Potted Plants", "Simple Bouquets"
        };

        private const int CardX = 24;
        private const int CardW = 792;
        private const int InnerW = 752;

        private readonly CustomerService _service;

        // Set only when editing
        private readonly CustomerDetailDto? _existing;

        /// <summary>All the customer's occasions as edited here; saved with the customer (existing ones keep their id).</summary>
        private readonly List<OccasionDto> _occasions = new();

        // Personal
        private readonly RoundedTextBox txtFirstName = new();
        private readonly RoundedTextBox txtLastName = new();
        private readonly RoundedTextBox txtContact = new();
        private readonly RoundedTextBox txtEmail = new();
        private readonly RoundedTextBox txtAddress = new();

        // Preferences
        private readonly ChipPicker _chipFlowers;
        private readonly ChipPicker _chipColors;
        private readonly ChipPicker _chipArrangements;
        private readonly RoundedTextBox txtNotes = new();

        // Occasions (any number: Birthday, Anniversary, Other)
        private readonly DataGridView gridOccasions = new();
        private readonly RoundedButton btnAddOccasion = new();
        private readonly RoundedButton btnEditOccasion = new();
        private readonly RoundedButton btnRemoveOccasion = new();

        // Consent
        private readonly CheckBox chkPrivacy = new();
        private readonly CheckBox chkMarketing = new();

        // Layout
        private readonly Panel pnlBody = new();
        private readonly Panel pnlFooter = new();
        private readonly Label lblHeading = new();
        private readonly RoundedButton btnSave = new();
        private readonly RoundedButton btnCancel = new();

        /// <summary>The saved customer's id (valid when DialogResult is OK).</summary>
        public int SavedCustomerId { get; private set; }

        /// <summary>
        /// Set (with DialogResult Cancel) when the number already belonged to an active customer and the user
        /// chose to open that customer's record instead of adding a new one.
        /// </summary>
        public int? ExistingCustomerId { get; private set; }

        // =========================================================
        // CONSTRUCTORS
        // =========================================================

        /// <summary>Add a new customer.</summary>
        public CustomerEditForm(CustomerService service)
        {
            _service = service;

            _chipFlowers = new ChipPicker(FlowerOptions, InnerW);
            _chipColors = new ChipPicker(ColorOptions, InnerW);
            _chipArrangements = new ChipPicker(ArrangementOptions, InnerW);

            BuildUi();
        }

        /// <summary>Edit an existing customer.</summary>
        public CustomerEditForm(CustomerService service, CustomerDetailDto existing)
            : this(service)
        {
            _existing = existing;

            // Copies, so Cancel leaves the customer's occasions untouched.
            _occasions.AddRange(existing.Occasions.Select(o => new OccasionDto
            {
                OccasionId = o.OccasionId,
                OccasionType = o.OccasionType,
                PersonAssociated = o.PersonAssociated,
                OccasionDate = o.OccasionDate,
                ReminderEnabled = o.ReminderEnabled
            }));

            Text = "Edit Customer";
            lblHeading.Text = "Edit Customer";

            LoadExisting(existing);
        }

        // =========================================================
        // BUILD UI
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Add Customer";
            ClientSize = new Size(860, 760);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            // ---------------- Footer ----------------

            pnlFooter.Dock = DockStyle.Bottom;
            pnlFooter.Height = 64;
            pnlFooter.BackColor = Color.White;

            btnSave.Text = "Save Customer";
            btnSave.Size = new Size(150, 38);
            btnSave.Margin = new Padding(8, 0, 0, 0);
            FloraTheme.StylePrimary(btnSave);
            btnSave.Click += BtnSave_Click;

            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(100, 38);
            btnCancel.Margin = new Padding(0);
            FloraTheme.StyleSecondary(btnCancel);
            btnCancel.DialogResult = DialogResult.Cancel;

            CancelButton = btnCancel;

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(24, 12, 24, 12),
                BackColor = Color.White
            };
            buttons.Controls.Add(btnCancel);   // rightmost
            buttons.Controls.Add(btnSave);

            var footerLine = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = FloraTheme.Border
            };

            pnlFooter.Controls.Add(buttons);
            pnlFooter.Controls.Add(footerLine);

            // ---------------- Body ----------------

            pnlBody.Dock = DockStyle.Fill;
            pnlBody.AutoScroll = true;
            pnlBody.AutoScrollMargin = new Size(0, 16);
            pnlBody.BackColor = FloraTheme.SoftBackground;

            lblHeading.Text = "New Customer Registration";
            lblHeading.Font = FloraTheme.Heading(18F);
            lblHeading.ForeColor = FloraTheme.PrimaryDark;
            lblHeading.AutoSize = true;
            lblHeading.UseMnemonic = false;
            lblHeading.Location = new Point(CardX, 20);

            var lblSub = new Label
            {
                Text = "Collect the customer's details, preferences and important dates.",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                Location = new Point(CardX + 2, 54)
            };

            pnlBody.Controls.Add(lblHeading);
            pnlBody.Controls.Add(lblSub);

            ConfigureInputs();

            int y = 88;
            y = BuildPersonalCard(y);
            y = BuildPreferencesCard(y);
            y = BuildOccasionsCard(y);
            BuildConsentCard(y);

            // Docking: body (Fill) is added first so it is docked last.
            Controls.Add(pnlBody);
            Controls.Add(pnlFooter);

            ResumeLayout(false);
            PerformLayout();
        }

        private void ConfigureInputs()
        {
            foreach (var box in new[]
            {
                txtFirstName, txtLastName, txtContact, txtEmail, txtAddress, txtNotes
            })
            {
                box.Font = FloraTheme.Regular(10F);
            }

            txtFirstName.MaxLength = 100;
            txtLastName.MaxLength = 100;
            txtContact.MaxLength = 30;
            txtEmail.MaxLength = 150;
            txtAddress.MaxLength = 300;
            txtNotes.MaxLength = 1000;

            txtFirstName.PlaceholderText = "Maria";
            txtLastName.PlaceholderText = "Santos";
            txtContact.PlaceholderText = "+63 912 345 6789";
            txtEmail.PlaceholderText = "maria@email.com";
            txtAddress.PlaceholderText = "Street, Barangay, City";
            txtNotes.PlaceholderText = "Any allergies, special requests, or staff notes...";

            txtNotes.Multiline = true;
            txtNotes.ScrollBars = ScrollBars.Vertical;
        }

        private Panel NewCard(string title, int y)
        {
            var card = new CardPanel
            {
                Location = new Point(CardX, y),
                Size = new Size(CardW, 200),
                Radius = 10
            };

            card.Controls.Add(new Label
            {
                Text = title,
                Font = FloraTheme.Heading(12F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 14)
            });

            card.Controls.Add(new Panel
            {
                Location = new Point(1, 44),
                Size = new Size(CardW - 2, 1),
                BackColor = FloraTheme.Border
            });

            pnlBody.Controls.Add(card);
            return card;
        }

        private static void AddField(Control card, string label, Control input, int x, int y, int width)
        {
            card.Controls.Add(new Label
            {
                Text = label,
                Font = FloraTheme.Bold(8.5F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                Location = new Point(x, y)
            });

            input.Location = new Point(x, y + 22);
            input.Width = width;
            card.Controls.Add(input);
        }

        private int BuildPersonalCard(int y)
        {
            var card = NewCard("Personal Information", y);

            AddField(card, "First Name *", txtFirstName, 20, 60, 366);
            AddField(card, "Last Name *", txtLastName, 406, 60, 366);
            AddField(card, "Contact Number *", txtContact, 20, 132, 366);
            AddField(card, "Email Address", txtEmail, 406, 132, 366);
            AddField(card, "Address", txtAddress, 20, 204, InnerW);

            card.Height = 292;
            return card.Bottom + 16;
        }

        private int BuildPreferencesCard(int y)
        {
            var card = NewCard("Customer Preferences", y);

            int cy = 60;
            cy = AddChipRow(card, "Preferred Flower Types", _chipFlowers, cy);
            cy = AddChipRow(card, "Preferred Colors", _chipColors, cy);
            cy = AddChipRow(card, "Preferred Arrangements", _chipArrangements, cy);

            AddField(card, "Notes / Special Preferences", txtNotes, 20, cy, InnerW);
            txtNotes.Height = 72;

            card.Height = cy + 22 + 72 + 24;
            return card.Bottom + 16;
        }

        private static int AddChipRow(Control card, string label, ChipPicker picker, int y)
        {
            card.Controls.Add(new Label
            {
                Text = label,
                Font = FloraTheme.Bold(8.5F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                Location = new Point(20, y)
            });

            picker.Location = new Point(20, y + 24);
            card.Controls.Add(picker);

            return y + 24 + picker.Height + 12;
        }

        /// <summary>Any number of birthdays, anniversaries and other occasions, added and edited in OccasionEditForm.</summary>
        private int BuildOccasionsCard(int y)
        {
            var card = NewCard("Important Occasions", y);

            FloraTheme.StyleGrid(gridOccasions);
            gridOccasions.Location = new Point(20, 60);
            gridOccasions.Size = new Size(InnerW, 170);
            gridOccasions.AutoGenerateColumns = false;
            gridOccasions.ReadOnly = true;
            gridOccasions.MultiSelect = false;
            gridOccasions.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridOccasions.RowTemplate.Height = 34;

            foreach (var (header, weight) in new[] { ("TYPE", 22f), ("PERSON", 46f), ("DATE", 20f), ("REMIND", 12f) })
            {
                gridOccasions.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = header,
                    FillWeight = weight,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
            }

            gridOccasions.SelectionChanged += (_, _) => UpdateOccasionButtons();
            gridOccasions.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditOccasion(); };
            card.Controls.Add(gridOccasions);

            foreach (var (btn, text, x, primary) in new[]
            {
                (btnAddOccasion, "Add Occasion", 20, true),
                (btnEditOccasion, "Edit", 172, false),
                (btnRemoveOccasion, "Remove", 264, false)
            })
            {
                btn.Text = text;
                btn.Size = new Size(text.Length > 6 ? 140 : 80, 34);
                btn.Location = new Point(x, 242);
                if (primary) FloraTheme.StylePrimary(btn); else FloraTheme.StyleSecondary(btn);
                card.Controls.Add(btn);
            }

            btnAddOccasion.Click += (_, _) => AddOccasion();
            btnEditOccasion.Click += (_, _) => EditOccasion();
            btnRemoveOccasion.Click += (_, _) => RemoveOccasion();

            RefreshOccasions();

            card.Height = 296;
            return card.Bottom + 16;
        }

        private void RefreshOccasions(int select = -1)
        {
            gridOccasions.Rows.Clear();

            foreach (var o in _occasions)
            {
                string person = string.IsNullOrWhiteSpace(o.PersonAssociated)
                    ? (string.Equals(o.OccasionType, "Birthday", StringComparison.OrdinalIgnoreCase) ? "(the customer)" : FloraTheme.Dash)
                    : o.PersonAssociated!;

                gridOccasions.Rows.Add(o.OccasionType ?? "Other", person, o.OccasionDate.ToString("MMM d, yyyy"), o.ReminderEnabled ? "Yes" : "No");
            }

            gridOccasions.ClearSelection();

            if (select >= 0 && select < gridOccasions.Rows.Count)
                gridOccasions.Rows[select].Selected = true;

            UpdateOccasionButtons();
        }

        private int SelectedOccasion => gridOccasions.SelectedRows.Count > 0 ? gridOccasions.SelectedRows[0].Index : -1;

        private void UpdateOccasionButtons() =>
            btnEditOccasion.Enabled = btnRemoveOccasion.Enabled = SelectedOccasion >= 0;

        private void AddOccasion()
        {
            using var dialog = new OccasionEditForm();

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            _occasions.Add(dialog.Result);
            RefreshOccasions(_occasions.Count - 1);
        }

        private void EditOccasion()
        {
            int i = SelectedOccasion;
            if (i < 0)
                return;

            using var dialog = new OccasionEditForm(_occasions[i]);

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            _occasions[i] = dialog.Result;
            RefreshOccasions(i);
        }

        private void RemoveOccasion()
        {
            int i = SelectedOccasion;
            if (i < 0)
                return;

            // Removed from the customer when the customer is saved (Cancel keeps it).
            _occasions.RemoveAt(i);
            RefreshOccasions(Math.Min(i, _occasions.Count - 1));
        }

        private void BuildConsentCard(int y)
        {
            var card = NewCard("Consent", y);

            chkPrivacy.Text =
                "The customer has given consent to collect and store their personal " +
                "information (Data Privacy Act of 2012). *";

            chkMarketing.Text =
                "The customer agrees to receive promotions and reminders by SMS or email.";

            foreach (var chk in new[] { chkPrivacy, chkMarketing })
            {
                chk.AutoSize = true;
                chk.MaximumSize = new Size(InnerW, 0);
                chk.Font = FloraTheme.Regular(9F);
            }

            chkPrivacy.Location = new Point(20, 60);
            chkMarketing.Location = new Point(20, 100);

            card.Controls.Add(chkPrivacy);
            card.Controls.Add(chkMarketing);

            card.Height = 150;
        }

        // =========================================================
        // LOAD EXISTING CUSTOMER
        // =========================================================

        private void LoadExisting(CustomerDetailDto c)
        {
            txtFirstName.Text = c.FirstName;
            txtLastName.Text = c.LastName;
            txtContact.Text = c.ContactNumber;
            txtEmail.Text = c.Email;
            txtAddress.Text = c.Address;

            _chipFlowers.SetFromCsv(c.PreferredFlowerTypes);
            _chipColors.SetFromCsv(c.PreferredColors);
            _chipArrangements.SetFromCsv(c.ArrangementPreferences);
            txtNotes.Text = c.Notes;

            RefreshOccasions();

            chkPrivacy.Checked = c.PrivacyConsent;
            chkMarketing.Checked = c.MarketingConsent;
        }

        // =========================================================
        // VALIDATE + SAVE
        // =========================================================

        private bool ValidateInputs()
        {
            if (string.IsNullOrWhiteSpace(txtFirstName.Text))
                return Fail("First name is required.", txtFirstName);

            if (string.IsNullOrWhiteSpace(txtLastName.Text))
                return Fail("Last name is required.", txtLastName);

            string contact = txtContact.Text.Trim();

            if (contact.Length == 0)
                return Fail("Contact number is required.", txtContact);

            if (contact.Count(char.IsDigit) < 7)
                return Fail("Please enter a valid contact number.", txtContact);

            string email = txtEmail.Text.Trim();

            if (email.Length > 0 &&
                !(MailAddress.TryCreate(email, out var parsed) && parsed.Address == email))
            {
                return Fail("Please enter a valid email address.", txtEmail);
            }

            if (!chkPrivacy.Checked)
            {
                return Fail(
                    "Data / privacy consent is required before saving customer information.",
                    chkPrivacy);
            }

            return true;
        }

        private bool Fail(string message, Control focus)
        {
            MessageBox.Show(
                this,
                message,
                "Please check the form",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            focus.Focus();
            return false;
        }

        private CustomerSaveRequest BuildRequest()
        {
            string first = txtFirstName.Text.Trim();
            string last = txtLastName.Text.Trim();

            var request = new CustomerSaveRequest
            {
                FirstName = first,
                LastName = last,
                ContactNumber = txtContact.Text.Trim(),
                Email = txtEmail.Text.Trim(),
                Address = txtAddress.Text.Trim(),

                PreferredFlowerTypes = _chipFlowers.ToCsv(),
                PreferredColors = _chipColors.ToCsv(),
                ArrangementPreferences = _chipArrangements.ToCsv(),
                Notes = txtNotes.Text.Trim(),

                MarketingConsent = chkMarketing.Checked,
                PrivacyConsent = chkPrivacy.Checked
            };

            // The whole list: occasions left out are removed, new ones (id 0) are added.
            // A birthday without a person is the customer's own, as before.
            foreach (var o in _occasions)
            {
                bool ownBirthday = string.Equals(o.OccasionType, "Birthday", StringComparison.OrdinalIgnoreCase)
                                   && string.IsNullOrWhiteSpace(o.PersonAssociated);

                request.Occasions.Add(new OccasionDto
                {
                    OccasionId = o.OccasionId,
                    OccasionType = o.OccasionType,
                    PersonAssociated = ownBirthday ? $"{first} {last}".Trim() : o.PersonAssociated,
                    OccasionDate = o.OccasionDate,
                    ReminderEnabled = o.ReminderEnabled
                });
            }

            return request;
        }

        private async void BtnSave_Click(object? sender, EventArgs e)
        {
            if (!ValidateInputs())
                return;

            CustomerSaveRequest request = BuildRequest();

            SetBusy(true);

            try
            {
                ApiResult<CustomerDetailDto> result = _existing == null
                    ? await _service.CreateAsync(request)
                    : await _service.UpdateAsync(_existing.CustomerId, request);

                if (!result.Success && CustomerService.DuplicateFrom(result) is DuplicateCustomerDto duplicate)
                {
                    var answer = MessageBox.Show(
                        this,
                        $"{duplicate.CustomerName} already has this number. Open that customer's record instead?",
                        "Customer already exists",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);

                    // No: stay here so the number can be corrected.
                    if (answer == DialogResult.Yes)
                    {
                        ExistingCustomerId = duplicate.CustomerId;
                        DialogResult = DialogResult.Cancel;
                    }

                    return;
                }

                if (!result.Success)
                {
                    MessageBox.Show(
                        this,
                        result.Message,
                        _existing == null
                            ? "Unable to add customer"
                            : "Unable to update customer",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);

                    return;
                }

                SavedCustomerId = result.Data?.CustomerId ?? _existing?.CustomerId ?? 0;

                // Setting DialogResult closes the dialog.
                DialogResult = DialogResult.OK;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            btnSave.Enabled = !busy;
            btnCancel.Enabled = !busy;
            btnSave.Text = busy ? "Saving..." : "Save Customer";
            UseWaitCursor = busy;
        }
    }
}
