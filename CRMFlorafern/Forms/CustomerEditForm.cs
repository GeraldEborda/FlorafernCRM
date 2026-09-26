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
    /// Place in: CRMFlorafern.winforms/Forms/CustomerEditForm.cs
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
        private readonly OccasionDto? _birthdayOriginal;
        private readonly OccasionDto? _anniversaryOriginal;
        private readonly List<OccasionDto> _preserved = new();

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

        // Occasions
        private readonly DateTimePicker dtpBirthday = new();
        private readonly RoundedTextBox txtBirthdayPerson = new();
        private readonly CheckBox chkBirthdayRemind = new();
        private readonly DateTimePicker dtpAnniversary = new();
        private readonly RoundedTextBox txtAnniversaryPersons = new();
        private readonly CheckBox chkAnniversaryRemind = new();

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

            _birthdayOriginal = existing.Occasions
                .FirstOrDefault(o => IsType(o, "Birthday"));

            _anniversaryOriginal = existing.Occasions
                .FirstOrDefault(o => IsType(o, "Anniversary"));

            // Anything that isn't the first birthday / anniversary is sent back
            // unchanged so editing a customer never deletes other occasions.
            foreach (var o in existing.Occasions)
            {
                if (!ReferenceEquals(o, _birthdayOriginal) &&
                    !ReferenceEquals(o, _anniversaryOriginal))
                {
                    _preserved.Add(o);
                }
            }

            Text = "Edit Customer";
            lblHeading.Text = "Edit Customer";

            LoadExisting(existing);
        }

        private static bool IsType(OccasionDto o, string type) =>
            string.Equals(o.OccasionType, type, StringComparison.OrdinalIgnoreCase);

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
                txtFirstName, txtLastName, txtContact, txtEmail, txtAddress,
                txtNotes, txtBirthdayPerson, txtAnniversaryPersons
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
            txtBirthdayPerson.MaxLength = 150;
            txtAnniversaryPersons.MaxLength = 150;

            txtFirstName.PlaceholderText = "Maria";
            txtLastName.PlaceholderText = "Santos";
            txtContact.PlaceholderText = "+63 912 345 6789";
            txtEmail.PlaceholderText = "maria@email.com";
            txtAddress.PlaceholderText = "Street, Barangay, City";
            txtNotes.PlaceholderText = "Any allergies, special requests, or staff notes...";
            txtBirthdayPerson.PlaceholderText = "Customer name";
            txtAnniversaryPersons.PlaceholderText = "e.g. Maria & Roberto";

            txtNotes.Multiline = true;
            txtNotes.ScrollBars = ScrollBars.Vertical;

            foreach (var dtp in new[] { dtpBirthday, dtpAnniversary })
            {
                dtp.Format = DateTimePickerFormat.Short;
                dtp.ShowCheckBox = true;
                dtp.Checked = false;
                dtp.Font = FloraTheme.Regular(10F);
            }

            chkBirthdayRemind.Text = "Send reminder";
            chkBirthdayRemind.Checked = true;
            chkBirthdayRemind.AutoSize = true;

            chkAnniversaryRemind.Text = "Send reminder";
            chkAnniversaryRemind.Checked = true;
            chkAnniversaryRemind.AutoSize = true;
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

        private int BuildOccasionsCard(int y)
        {
            var card = NewCard("Important Occasions", y);

            AddOccasionRow(card, "Birthday", "Person", dtpBirthday, txtBirthdayPerson, chkBirthdayRemind, 56);
            AddOccasionRow(card, "Anniversary", "Persons", dtpAnniversary, txtAnniversaryPersons, chkAnniversaryRemind, 156);

            card.Height = 262;
            return card.Bottom + 16;
        }

        private static void AddOccasionRow(
            Control card,
            string title,
            string personLabel,
            DateTimePicker dtp,
            Control person,
            CheckBox remind,
            int y)
        {
            card.Controls.Add(new Label
            {
                Text = title.ToUpperInvariant(),
                Font = FloraTheme.Bold(8.5F),
                ForeColor = FloraTheme.Primary,
                AutoSize = true,
                Location = new Point(20, y)
            });

            AddField(card, "Date (tick to set)", dtp, 20, y + 22, 190);
            AddField(card, personLabel, person, 232, y + 22, 300);

            remind.Location = new Point(556, y + 22 + 22 + 10);
            card.Controls.Add(remind);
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

            if (_birthdayOriginal != null)
            {
                SetDate(dtpBirthday, _birthdayOriginal.OccasionDate);
                txtBirthdayPerson.Text = _birthdayOriginal.PersonAssociated ?? string.Empty;
                chkBirthdayRemind.Checked = _birthdayOriginal.ReminderEnabled;
            }

            if (_anniversaryOriginal != null)
            {
                SetDate(dtpAnniversary, _anniversaryOriginal.OccasionDate);
                txtAnniversaryPersons.Text = _anniversaryOriginal.PersonAssociated ?? string.Empty;
                chkAnniversaryRemind.Checked = _anniversaryOriginal.ReminderEnabled;
            }

            chkPrivacy.Checked = c.PrivacyConsent;
            chkMarketing.Checked = c.MarketingConsent;
        }

        private static void SetDate(DateTimePicker dtp, DateTime date)
        {
            if (date < dtp.MinDate) date = dtp.MinDate;
            if (date > dtp.MaxDate) date = dtp.MaxDate;

            dtp.Value = date;
            dtp.Checked = true;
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

            if (dtpBirthday.Checked)
            {
                string person = txtBirthdayPerson.Text.Trim();

                request.Occasions.Add(new OccasionDto
                {
                    OccasionId = _birthdayOriginal?.OccasionId ?? 0,
                    OccasionType = "Birthday",
                    PersonAssociated = person.Length > 0 ? person : $"{first} {last}".Trim(),
                    OccasionDate = dtpBirthday.Value.Date,
                    ReminderEnabled = chkBirthdayRemind.Checked
                });
            }

            if (dtpAnniversary.Checked)
            {
                string persons = txtAnniversaryPersons.Text.Trim();

                request.Occasions.Add(new OccasionDto
                {
                    OccasionId = _anniversaryOriginal?.OccasionId ?? 0,
                    OccasionType = "Anniversary",
                    PersonAssociated = persons.Length > 0 ? persons : null,
                    OccasionDate = dtpAnniversary.Value.Date,
                    ReminderEnabled = chkAnniversaryRemind.Checked
                });
            }

            // Other occasion types (and extra birthdays) are kept as they were.
            request.Occasions.AddRange(_preserved);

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
