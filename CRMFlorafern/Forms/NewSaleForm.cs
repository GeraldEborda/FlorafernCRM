using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// New Sale Transaction: 1 Customer, 2 Items, 3 Payment, 4 Loyalty, 5 Confirm  -> Sale Complete.
    /// Opened as a dialog:  using var f = new NewSaleForm(api, session, preselectedCustomerId);
    ///                      f.ShowDialog(this);   if (f.SaleCompleted) { ...refresh... }
    /// </summary>
    public class NewSaleForm : Form
    {
        private sealed class CartLine
        {
            public ProductDto Product { get; init; } = new();
            public int Quantity { get; set; }
        }

        private static readonly string[] StepNames = { "Customer", "Items", "Payment", "Loyalty", "Confirm" };

        private readonly CustomerService _customerService;
        private readonly SalesService _salesService;
        private readonly SessionContext _session;
        private readonly int _preselectCustomerId;

        private List<CustomerListItemDto> _customers = new();
        private List<ProductDto> _products = new();
        private readonly List<CartLine> _cart = new();
        private readonly Dictionary<int, ProductTile> _tiles = new();

        private CustomerListItemDto? _customer;
        private SaleReceiptDto? _receipt;
        private int _step;

        /// <summary>True once the sale was saved (the caller should refresh its list).</summary>
        public bool SaleCompleted { get; private set; }

        // ---- layout ----
        private readonly Label lblBreadcrumb = new();
        private readonly Label lblTitle = new();
        private readonly StepIndicator steps = new(StepNames);
        private readonly CardPanel cardStep = new();
        private readonly Label lblStepTitle = new();
        private readonly Panel pnlPages = new();
        private readonly RoundedButton btnBack = new();
        private readonly RoundedButton btnNext = new();
        private readonly CardPanel cardSummary = new();
        private readonly Panel pnlSummaryBody = new();

        // ---- pages ----
        private readonly Panel pageCustomer = new();
        private readonly Panel pageItems = new();
        private readonly Panel pagePayment = new();
        private readonly Panel pageLoyalty = new();
        private readonly Panel pageConfirm = new();
        private readonly Panel pageDone = new();

        // page 1
        private readonly RoundedTextBox txtCustomerSearch = new();
        private readonly ListBox lstCustomers = new();
        private readonly RoundedButton btnRegister = new();

        // page 2
        private readonly FlowLayoutPanel flowProducts = new();
        private readonly DataGridView gridCart = new();

        // page 3
        private readonly ChipPicker chipMethod = new(new[] { "Cash", "GCash", "PayMaya", "Card" }, 602);
        private readonly RadioButton rbFull = new();
        private readonly RadioButton rbPartial = new();
        private readonly RadioButton rbCredit = new();
        private readonly Label lblPartial = new();
        private readonly RoundedTextBox txtPartial = new();
        private readonly Label lblPaymentHint = new();

        // page 4
        private readonly Label lblPointsCurrent = new();
        private readonly Label lblPointsEarn = new();
        private readonly Label lblPointsNew = new();
        private readonly Label lblRedeem = new();
        private readonly NumericUpDown numRedeem = new();
        private readonly Label lblRedeemHint = new();

        // page 4: manual discount (needs Manager/Owner approval)
        private readonly CheckBox chkDiscount = new();
        private readonly Panel pnlDiscount = new();
        private readonly RadioButton rbPercent = new();
        private readonly RadioButton rbAmount = new();
        private readonly RoundedTextBox txtDiscountValue = new();
        private readonly RoundedTextBox txtDiscountCode = new();
        private readonly RoundedTextBox txtDiscountReason = new();
        private readonly Label lblDiscountHint = new();

        // page 5 / done
        private readonly Panel pnlConfirm = new();
        private readonly Panel pnlReceipt = new();
        private readonly RoundedButton btnDone = new();
        private readonly RoundedButton btnPrint = new();
        private readonly Label lblDoneTitle = new();

        public NewSaleForm(ApiClient api, SessionContext session, int preselectCustomerId = 0)
        {
            _customerService = new CustomerService(api);
            _salesService = new SalesService(api);
            _session = session;
            _preselectCustomerId = preselectCustomerId;

            BuildUi();

            Load += async (_, _) => await LoadDataAsync();
        }

        // =========================================================
        // MONEY / RULES
        // =========================================================

        private decimal Subtotal => _cart.Sum(l => l.Product.UnitPrice * l.Quantity);

        /// <summary>
        /// Most points this sale can use (1 point = ₱1, in steps of 100): the customer's balance and the
        /// subtotal, whichever is lower, rounded down to 100.
        /// </summary>
        private int MaxRedeem =>
            _customer == null ? 0 : (int)Math.Min(_customer.LoyaltyPoints, Math.Floor(Subtotal)) / 100 * 100;

        private bool CanRedeem => MaxRedeem >= 100;

        private int PointsToRedeem => Math.Min((int)numRedeem.Value / 100 * 100, MaxRedeem);

        /// <summary>What is left after redeeming points; a manual discount applies to this.</summary>
        private decimal AfterPoints => Subtotal - PointsToRedeem;

        /// <summary>The number typed for the discount (a percentage or pesos); 0 when not applying one.</summary>
        private decimal DiscountValue =>
            chkDiscount.Checked && TryParseMoney(txtDiscountValue.Text.Replace("%", string.Empty), out decimal v) && v > 0m ? v : 0m;

        /// <summary>The manual discount in pesos, worked out the same way as the API does.</summary>
        private decimal ManualDiscount
        {
            get
            {
                decimal v = DiscountValue;
                if (v <= 0m)
                    return 0m;

                decimal pesos = rbPercent.Checked
                    ? Math.Round(AfterPoints * Math.Min(v, 100m) / 100m, 2, MidpointRounding.AwayFromZero)
                    : Math.Round(v, 2, MidpointRounding.AwayFromZero);

                return Math.Min(pesos, AfterPoints);
            }
        }

        /// <summary>Florists need a Manager or Owner to approve a discount on the spot; Managers and Owners approve their own.</summary>
        private bool NeedsApproval => ManualDiscount > 0m && !(_session.IsOwner || _session.IsManager);

        /// <summary>"10%" or "₱150.00", for the summary and the approval dialog.</summary>
        private string DiscountLabel =>
            rbPercent.Checked ? $"{DiscountValue:0.##}%" : FloraTheme.Money(ManualDiscount);

        private decimal Total => AfterPoints - ManualDiscount;

        private int PointsEarned => (int)Math.Floor(Total / 100m);

        private static bool TryParseMoney(string text, out decimal value)
        {
            string cleaned = (text ?? string.Empty).Replace(FloraTheme.Peso, string.Empty).Trim();
            return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.CurrentCulture, out value);
        }

        private decimal AmountPaidNow()
        {
            if (rbCredit.Checked)
                return 0m;

            if (rbPartial.Checked)
            {
                TryParseMoney(txtPartial.Text, out decimal partial);
                return Math.Max(0m, Math.Min(partial, Total));
            }

            return Total;
        }

        // =========================================================
        // BUILD UI
        // =========================================================

        private void BuildUi()
        {
            SuspendLayout();

            Text = "Florafern CRM - New Sale";
            Icon = Branding.AppIcon;
            ClientSize = new Size(1040, 700);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            lblBreadcrumb.Text = "Sales  /  New Sale";
            lblBreadcrumb.ForeColor = FloraTheme.TextMuted;
            lblBreadcrumb.AutoSize = true;
            lblBreadcrumb.UseMnemonic = false;
            lblBreadcrumb.Location = new Point(26, 14);

            lblTitle.Text = "New Sale Transaction";
            lblTitle.Font = FloraTheme.Heading(18F);
            lblTitle.ForeColor = FloraTheme.PrimaryDark;
            lblTitle.AutoSize = true;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(24, 34);

            steps.Location = new Point(24, 76);
            steps.Size = new Size(650, 36);

            // ---------------- left card ----------------

            cardStep.Location = new Point(24, 122);
            cardStep.Size = new Size(650, 556);

            lblStepTitle.Font = FloraTheme.Heading(12.5F);
            lblStepTitle.ForeColor = FloraTheme.TextDark;
            lblStepTitle.AutoSize = true;
            lblStepTitle.UseMnemonic = false;
            lblStepTitle.Location = new Point(24, 16);
            cardStep.Controls.Add(lblStepTitle);

            cardStep.Controls.Add(new Panel
            {
                Location = new Point(1, 50),
                Size = new Size(648, 1),
                BackColor = FloraTheme.Border
            });

            pnlPages.Location = new Point(24, 66);
            pnlPages.Size = new Size(602, 400);
            pnlPages.BackColor = Color.White;
            cardStep.Controls.Add(pnlPages);

            BuildCustomerPage();
            BuildItemsPage();
            BuildPaymentPage();
            BuildLoyaltyPage();
            BuildConfirmPage();
            BuildDonePage();

            btnBack.Size = new Size(110, 42);
            btnBack.Location = new Point(24, 490);
            FloraTheme.StyleSecondary(btnBack);
            btnBack.Click += BtnBack_Click;

            btnNext.Size = new Size(170, 42);
            btnNext.Location = new Point(650 - 24 - 170, 490);
            FloraTheme.StylePrimary(btnNext);
            btnNext.Click += BtnNext_Click;

            cardStep.Controls.Add(btnBack);
            cardStep.Controls.Add(btnNext);

            // ---------------- right card ----------------

            cardSummary.Location = new Point(690, 122);
            cardSummary.Size = new Size(326, 556);

            cardSummary.Controls.Add(new Label
            {
                Text = "Order Summary",
                Font = FloraTheme.Heading(12.5F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, 16)
            });

            cardSummary.Controls.Add(new Panel
            {
                Location = new Point(1, 50),
                Size = new Size(324, 1),
                BackColor = FloraTheme.Border
            });

            pnlSummaryBody.Location = new Point(18, 62);
            pnlSummaryBody.Size = new Size(290, 480);
            pnlSummaryBody.BackColor = Color.White;
            cardSummary.Controls.Add(pnlSummaryBody);

            Controls.Add(lblBreadcrumb);
            Controls.Add(lblTitle);
            Controls.Add(steps);
            Controls.Add(cardStep);
            Controls.Add(cardSummary);

            ResumeLayout(false);
            PerformLayout();

            GoToStep(0);
        }

        // ---------------------------------------------------------
        // page 1: customer
        // ---------------------------------------------------------

        private void BuildCustomerPage()
        {
            pageCustomer.Dock = DockStyle.Fill;
            pageCustomer.BackColor = Color.White;

            txtCustomerSearch.Icon = IconKind.Search;
            txtCustomerSearch.PlaceholderText = "Search customer by name" + FloraTheme.Ellipsis;
            txtCustomerSearch.Location = new Point(0, 0);
            txtCustomerSearch.Width = 602;
            txtCustomerSearch.TextChanged += (_, _) => FillCustomerList();

            lstCustomers.Location = new Point(0, 48);
            lstCustomers.Size = new Size(602, 290);
            lstCustomers.BorderStyle = BorderStyle.None;
            lstCustomers.BackColor = Color.White;
            lstCustomers.DrawMode = DrawMode.OwnerDrawFixed;
            lstCustomers.ItemHeight = 58;
            lstCustomers.IntegralHeight = false;
            lstCustomers.DrawItem += LstCustomers_DrawItem;
            lstCustomers.SelectedIndexChanged += (_, _) =>
            {
                _customer = lstCustomers.SelectedItem as CustomerListItemDto;
                numRedeem.Value = 0;
                UpdateRedeemLimit();
                RefreshSummary();
            };

            btnRegister.Text = "Register New Customer";
            btnRegister.Icon = IconKind.Plus;
            btnRegister.Location = new Point(0, 350);
            btnRegister.Size = new Size(602, 42);
            FloraTheme.StyleSecondary(btnRegister);
            btnRegister.ForeColor = FloraTheme.Primary;
            btnRegister.Click += BtnRegister_Click;

            pageCustomer.Controls.Add(txtCustomerSearch);
            pageCustomer.Controls.Add(lstCustomers);
            pageCustomer.Controls.Add(btnRegister);
            pnlPages.Controls.Add(pageCustomer);
        }

        // ---------------------------------------------------------
        // page 2: items
        // ---------------------------------------------------------

        private void BuildItemsPage()
        {
            pageItems.Dock = DockStyle.Fill;
            pageItems.BackColor = Color.White;
            pageItems.Visible = false;

            pageItems.Controls.Add(new Label
            {
                Text = "Click a product to add it to the order",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(0, 0)
            });

            flowProducts.Location = new Point(0, 24);
            flowProducts.Size = new Size(602, 196);
            flowProducts.AutoScroll = true;
            flowProducts.WrapContents = true;
            flowProducts.FlowDirection = FlowDirection.LeftToRight;
            flowProducts.BackColor = Color.White;

            FloraTheme.StyleGrid(gridCart);
            gridCart.Location = new Point(0, 230);
            gridCart.Size = new Size(602, 168);
            gridCart.AutoGenerateColumns = false;
            gridCart.ColumnHeadersHeight = 30;
            gridCart.RowTemplate.Height = 34;

            gridCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colProduct",
                HeaderText = "ITEM",
                FillWeight = 100,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            gridCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colQty",
                HeaderText = "QTY",
                Width = 56,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            gridCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colSub",
                HeaderText = "SUBTOTAL",
                Width = 100,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            gridCart.Columns["colQty"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            gridCart.Columns["colSub"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            gridCart.Columns["colSub"]!.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;

            gridCart.Columns.Add(CartButton("colMinus", "\u2212"));
            gridCart.Columns.Add(CartButton("colPlus", "+"));
            gridCart.Columns.Add(CartButton("colRemove", "\u00D7"));

            gridCart.CellContentClick += GridCart_CellContentClick;

            pageItems.Controls.Add(flowProducts);
            pageItems.Controls.Add(gridCart);
            pnlPages.Controls.Add(pageItems);
        }

        private static DataGridViewButtonColumn CartButton(string name, string text)
        {
            var col = new DataGridViewButtonColumn
            {
                Name = name,
                HeaderText = string.Empty,
                Text = text,
                UseColumnTextForButtonValue = true,
                FlatStyle = FlatStyle.Flat,
                Width = 36,
                MinimumWidth = 36,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            col.DefaultCellStyle.BackColor = FloraTheme.SoftPurple;
            col.DefaultCellStyle.ForeColor = FloraTheme.Primary;
            col.DefaultCellStyle.SelectionBackColor = FloraTheme.SoftPurple;
            col.DefaultCellStyle.SelectionForeColor = FloraTheme.Primary;
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            col.DefaultCellStyle.Padding = new Padding(3);

            return col;
        }

        // ---------------------------------------------------------
        // page 3: payment
        // ---------------------------------------------------------

        private void BuildPaymentPage()
        {
            pagePayment.Dock = DockStyle.Fill;
            pagePayment.BackColor = Color.White;
            pagePayment.Visible = false;

            pagePayment.Controls.Add(MakeCaption("Payment method", 0, 0));

            chipMethod.SingleSelect = true;
            chipMethod.SelectValue("Cash");
            chipMethod.Location = new Point(0, 28);
            pagePayment.Controls.Add(chipMethod);

            pagePayment.Controls.Add(MakeCaption("How will the customer pay?", 0, 92));

            ConfigureRadio(rbFull, "Pay in full now", 0, 122);
            ConfigureRadio(rbPartial, "Partial payment (pay part now, the rest later)", 0, 156);
            ConfigureRadio(rbCredit, "On credit (customer pays later)", 0, 190);
            rbFull.Checked = true;

            lblPartial.Text = "Amount paid now";
            lblPartial.Font = FloraTheme.Bold(8.5F);
            lblPartial.AutoSize = true;
            lblPartial.Location = new Point(28, 228);
            lblPartial.Visible = false;

            txtPartial.Location = new Point(28, 250);
            txtPartial.Width = 240;
            txtPartial.PlaceholderText = "0.00";
            txtPartial.Visible = false;
            txtPartial.TextChanged += (_, _) => UpdatePaymentHint();

            lblPaymentHint.Location = new Point(0, 316);
            lblPaymentHint.Size = new Size(602, 60);
            lblPaymentHint.ForeColor = FloraTheme.TextMuted;
            lblPaymentHint.Font = FloraTheme.Regular(9.5F);

            EventHandler changed = (_, _) =>
            {
                lblPartial.Visible = rbPartial.Checked;
                txtPartial.Visible = rbPartial.Checked;
                UpdatePaymentHint();
            };

            rbFull.CheckedChanged += changed;
            rbPartial.CheckedChanged += changed;
            rbCredit.CheckedChanged += changed;

            pagePayment.Controls.Add(lblPartial);
            pagePayment.Controls.Add(txtPartial);
            pagePayment.Controls.Add(lblPaymentHint);
            pnlPages.Controls.Add(pagePayment);
        }

        private static Label MakeCaption(string text, int x, int y) => new()
        {
            Text = text,
            Font = FloraTheme.Bold(9.5F),
            ForeColor = FloraTheme.TextDark,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y)
        };

        private void ConfigureRadio(RadioButton rb, string text, int x, int y)
        {
            rb.Text = text;
            rb.Font = FloraTheme.Regular(10F);
            rb.ForeColor = FloraTheme.TextDark;
            rb.AutoSize = true;
            rb.UseMnemonic = false;
            rb.Location = new Point(x, y);
            rb.Cursor = Cursors.Hand;
            pagePayment.Controls.Add(rb);
        }

        private void UpdatePaymentHint()
        {
            if (rbCredit.Checked)
            {
                lblPaymentHint.Text =
                    $"The full amount ({FloraTheme.Money(Subtotal)}) will be added to the customer's balance.";
            }
            else if (rbPartial.Checked)
            {
                TryParseMoney(txtPartial.Text, out decimal partial);

                lblPaymentHint.Text = partial > 0m && partial < Subtotal
                    ? $"Paid now: {FloraTheme.Money(partial)}.  Remaining balance: {FloraTheme.Money(Subtotal - partial)}."
                    : $"Enter an amount greater than zero and less than {FloraTheme.Money(Subtotal)}.";
            }
            else
            {
                lblPaymentHint.Text = $"The customer pays {FloraTheme.Money(Subtotal)} now.";
            }
        }

        // ---------------------------------------------------------
        // page 4: loyalty
        // ---------------------------------------------------------

        private void BuildLoyaltyPage()
        {
            pageLoyalty.Dock = DockStyle.Fill;
            pageLoyalty.BackColor = Color.White;
            pageLoyalty.Visible = false;

            // Compact enough to leave room for the discount section below (the page is 400px tall).
            var box = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(602, 106),
                FillColor = Color.FromArgb(247, 244, 255),
                BorderColor = Color.FromArgb(229, 222, 252),
                CornerColor = Color.White,
                Radius = 10
            };

            AddLoyaltyRow(box, "Current Points", lblPointsCurrent, 12);
            AddLoyaltyRow(box, "Points Earned from This Purchase", lblPointsEarn, 44);
            AddLoyaltyRow(box, "New Total (if not redeeming)", lblPointsNew, 76);

            lblRedeem.Text = "Points to redeem (1 point = " + FloraTheme.Peso + "1, in steps of 100)";
            lblRedeem.Font = FloraTheme.Bold(10F);
            lblRedeem.ForeColor = FloraTheme.TextDark;
            lblRedeem.AutoSize = true;
            lblRedeem.UseMnemonic = false;
            lblRedeem.Location = new Point(4, 118);

            numRedeem.Font = FloraTheme.Regular(10F);
            numRedeem.Minimum = 0;
            numRedeem.Maximum = 0;
            numRedeem.Increment = 100;
            numRedeem.ThousandsSeparator = true;
            numRedeem.TextAlign = HorizontalAlignment.Right;
            numRedeem.Width = 120;
            numRedeem.Location = new Point(482, 114);
            numRedeem.ValueChanged += (_, _) =>
            {
                // Typed values snap down to a multiple of 100 (the API only accepts those).
                decimal snapped = Math.Floor(numRedeem.Value / 100m) * 100m;
                if (snapped != numRedeem.Value)
                {
                    numRedeem.Value = snapped;
                    return;
                }

                RefreshLoyalty();
                RefreshDiscount();
                RefreshSummary();
            };

            lblRedeemHint.Font = FloraTheme.Regular(9F);
            lblRedeemHint.ForeColor = FloraTheme.TextMuted;
            lblRedeemHint.AutoSize = false;
            lblRedeemHint.Size = new Size(576, 34);
            lblRedeemHint.Location = new Point(26, 142);

            pageLoyalty.Controls.Add(box);
            pageLoyalty.Controls.Add(lblRedeem);
            pageLoyalty.Controls.Add(numRedeem);
            pageLoyalty.Controls.Add(lblRedeemHint);

            BuildDiscountSection();

            pnlPages.Controls.Add(pageLoyalty);
        }

        /// <summary>Optional manual discount: % or pesos, an optional promo code and a required reason.</summary>
        private void BuildDiscountSection()
        {
            chkDiscount.Text = "Apply a discount";
            chkDiscount.Font = FloraTheme.Bold(10F);
            chkDiscount.ForeColor = FloraTheme.TextDark;
            chkDiscount.AutoSize = true;
            chkDiscount.UseMnemonic = false;
            chkDiscount.Location = new Point(4, 184);
            chkDiscount.CheckedChanged += (_, _) =>
            {
                pnlDiscount.Visible = chkDiscount.Checked;
                RefreshDiscount();
                RefreshSummary();
            };

            pnlDiscount.Location = new Point(0, 212);
            pnlDiscount.Size = new Size(602, 188);
            pnlDiscount.BackColor = Color.White;
            pnlDiscount.Visible = false;

            // The radios live in their own panel, so they are a separate group from the payment radios.
            rbPercent.Text = "Percent (%)";
            rbAmount.Text = "Amount (" + FloraTheme.Peso + ")";
            foreach (var (rb, x) in new[] { (rbPercent, 26), (rbAmount, 150) })
            {
                rb.Font = FloraTheme.Regular(9.5F);
                rb.AutoSize = true;
                rb.UseMnemonic = false;
                rb.Location = new Point(x, 0);
                rb.Cursor = Cursors.Hand;
                rb.CheckedChanged += (_, _) => { RefreshDiscount(); RefreshSummary(); };
                pnlDiscount.Controls.Add(rb);
            }
            rbPercent.Checked = true;

            AddDiscountField("Discount", txtDiscountValue, 26, 28, 130, "e.g. 10");
            AddDiscountField("Promo code (optional)", txtDiscountCode, 176, 28, 170, "e.g. VDAY15");
            AddDiscountField("Reason (required)", txtDiscountReason, 26, 88, 556, "e.g. Regular customer, damaged stems, event promo");
            txtDiscountCode.MaxLength = 30;
            txtDiscountReason.MaxLength = 200;
            txtDiscountValue.TextChanged += (_, _) => { RefreshDiscount(); RefreshSummary(); };

            lblDiscountHint.Font = FloraTheme.Regular(9F);
            lblDiscountHint.ForeColor = FloraTheme.TextMuted;
            lblDiscountHint.AutoSize = false;
            lblDiscountHint.Size = new Size(556, 36);
            lblDiscountHint.Location = new Point(26, 148);
            pnlDiscount.Controls.Add(lblDiscountHint);

            pageLoyalty.Controls.Add(chkDiscount);
            pageLoyalty.Controls.Add(pnlDiscount);
        }

        private void AddDiscountField(string caption, RoundedTextBox box, int x, int y, int width, string placeholder)
        {
            pnlDiscount.Controls.Add(new Label
            {
                Text = caption,
                Font = FloraTheme.Bold(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(x, y)
            });

            box.Location = new Point(x, y + 18);
            box.Width = width;
            box.PlaceholderText = placeholder;
            pnlDiscount.Controls.Add(box);
        }

        /// <summary>Shows how much the discount takes off and whether it needs approval.</summary>
        private void RefreshDiscount()
        {
            if (!chkDiscount.Checked)
                return;

            decimal v = DiscountValue;

            if (v <= 0m)
            {
                lblDiscountHint.Text = rbPercent.Checked
                    ? "Enter the percentage to take off."
                    : "Enter the amount in pesos to take off.";
                lblDiscountHint.ForeColor = FloraTheme.TextMuted;
                return;
            }

            string approval = NeedsApproval
                ? "A Manager or Owner will be asked to approve it when you complete the sale."
                : "You approve this discount yourself; it is recorded in the audit log with the reason.";

            lblDiscountHint.Text =
                $"{FloraTheme.Money(ManualDiscount)} off {FloraTheme.Money(AfterPoints)}  →  new total {FloraTheme.Money(Total)}.  {approval}";
            lblDiscountHint.ForeColor = NeedsApproval ? FloraTheme.Warning : FloraTheme.TextMuted;
        }

        private static void AddLoyaltyRow(Control parent, string caption, Label value, int y)
        {
            parent.Controls.Add(new Label
            {
                Text = caption,
                ForeColor = FloraTheme.TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(20, y)
            });

            value.Font = FloraTheme.Bold(10.5F);
            value.ForeColor = FloraTheme.Primary;
            value.BackColor = Color.Transparent;
            value.AutoSize = false;
            value.TextAlign = ContentAlignment.MiddleRight;
            value.Size = new Size(200, 22);
            value.Location = new Point(380, y - 3);
            parent.Controls.Add(value);
        }

        private void RefreshLoyalty()
        {
            int current = _customer?.LoyaltyPoints ?? 0;

            lblPointsCurrent.Text = $"{current:N0} pts";
            lblPointsEarn.Text = $"+{PointsEarned} pts";
            lblPointsEarn.ForeColor = FloraTheme.Success;
            lblPointsNew.Text = $"{current + (int)Math.Floor(Subtotal / 100m):N0} pts";

            UpdateRedeemLimit();

            if (!CanRedeem)
            {
                lblRedeemHint.Text = current < 100
                    ? $"The customer has {current:N0} points. At least 100 points are needed to redeem."
                    : "The order is too small to use a discount.";
            }
            else
            {
                lblRedeemHint.Text = PointsToRedeem > 0
                    ? $"Using {PointsToRedeem:N0} of {current:N0} points lowers the total by {FloraTheme.Money(PointsToRedeem)}. " +
                      $"Up to {MaxRedeem:N0} can be used on this sale."
                    : $"The customer has {current:N0} points. Up to {MaxRedeem:N0} can be used on this sale (" +
                      $"{FloraTheme.Money(MaxRedeem)} off).";
            }
        }

        /// <summary>The redeem box allows 0 to MaxRedeem; lowering the maximum also lowers the chosen amount.</summary>
        private void UpdateRedeemLimit()
        {
            decimal max = MaxRedeem;

            if (numRedeem.Maximum != max)
                numRedeem.Maximum = max;   // clamps Value when it is higher

            numRedeem.Enabled = CanRedeem;
        }

        // ---------------------------------------------------------
        // page 5 + done
        // ---------------------------------------------------------

        private void BuildConfirmPage()
        {
            pageConfirm.Dock = DockStyle.Fill;
            pageConfirm.BackColor = Color.White;
            pageConfirm.Visible = false;

            pnlConfirm.Dock = DockStyle.Fill;
            pnlConfirm.BackColor = Color.White;
            pageConfirm.Controls.Add(pnlConfirm);
            pnlPages.Controls.Add(pageConfirm);
        }

        private void BuildDonePage()
        {
            pageDone.Dock = DockStyle.Fill;
            pageDone.BackColor = Color.White;
            pageDone.Visible = false;

            var check = new Panel
            {
                Size = new Size(64, 64),
                Location = new Point((602 - 64) / 2, 0),
                BackColor = Color.White
            };

            check.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var brush = new SolidBrush(FloraTheme.SuccessSoft))
                    g.FillEllipse(brush, 0, 0, 63, 63);

                using var pen = new Pen(FloraTheme.Success, 4f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };

                g.DrawLines(pen, new[] { new PointF(19, 33), new PointF(28, 42), new PointF(45, 22) });
            };

            lblDoneTitle.Text = "Sale Complete!";
            lblDoneTitle.Font = FloraTheme.Heading(18F);
            lblDoneTitle.ForeColor = FloraTheme.TextDark;
            lblDoneTitle.AutoSize = false;
            lblDoneTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblDoneTitle.Size = new Size(602, 36);
            lblDoneTitle.Location = new Point(0, 74);

            pnlReceipt.Location = new Point(60, 122);
            pnlReceipt.Size = new Size(482, 270);
            pnlReceipt.BackColor = Color.White;

            pageDone.Controls.Add(check);
            pageDone.Controls.Add(lblDoneTitle);
            pageDone.Controls.Add(pnlReceipt);
            pnlPages.Controls.Add(pageDone);

            btnDone.Text = "Done";
            btnDone.Size = new Size(170, 42);
            btnDone.Location = new Point(650 - 24 - 170, 490);
            FloraTheme.StylePrimary(btnDone);
            btnDone.Visible = false;
            btnDone.Click += (_, _) => { DialogResult = DialogResult.OK; };

            btnPrint.Text = "Print Receipt";
            btnPrint.Size = new Size(150, 42);
            btnPrint.Location = new Point(650 - 24 - 170 - 12 - 150, 490);
            FloraTheme.StyleSecondary(btnPrint);
            btnPrint.Visible = false;
            btnPrint.Click += (_, _) => PrintReceipt();

            cardStep.Controls.Add(btnDone);
            cardStep.Controls.Add(btnPrint);
        }

        // =========================================================
        // LOAD DATA
        // =========================================================

        private async Task LoadDataAsync()
        {
            UseWaitCursor = true;

            try
            {
                var customersTask = _customerService.GetAllAsync();
                var productsTask = _salesService.GetProductsAsync();

                var customers = await customersTask;
                var products = await productsTask;

                if (this.IsGone())
                    return;

                if (!customers.Success || !products.Success)
                {
                    MessageBox.Show(
                        this,
                        customers.Success ? products.Message : customers.Message,
                        "Unable to load data",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);

                    DialogResult = DialogResult.Cancel;
                    return;
                }

                _customers = (customers.Data ?? new List<CustomerListItemDto>())
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.FullName)
                    .ToList();

                _products = (products.Data ?? new List<ProductDto>())
                    .Where(p => p.IsActive)
                    .OrderBy(p => p.ProductName)
                    .ToList();

                BuildProductTiles();
                FillCustomerList();

                if (_preselectCustomerId > 0)
                    SelectCustomer(_preselectCustomerId);
            }
            finally
            {
                if (!this.IsGone())
                    UseWaitCursor = false;
            }
        }

        // =========================================================
        // CUSTOMERS
        // =========================================================

        private void FillCustomerList()
        {
            string term = txtCustomerSearch.Text.Trim();
            int keep = _customer?.CustomerId ?? 0;

            var list = string.IsNullOrEmpty(term)
                ? _customers
                : _customers.Where(c =>
                        c.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        c.ContactNumber.Contains(term, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            lstCustomers.BeginUpdate();
            lstCustomers.Items.Clear();

            foreach (var c in list)
                lstCustomers.Items.Add(c);

            lstCustomers.EndUpdate();

            if (keep > 0)
                SelectCustomer(keep);
        }

        private void SelectCustomer(int customerId)
        {
            for (int i = 0; i < lstCustomers.Items.Count; i++)
            {
                if (lstCustomers.Items[i] is CustomerListItemDto c && c.CustomerId == customerId)
                {
                    lstCustomers.SelectedIndex = i;
                    return;
                }
            }
        }

        private void LstCustomers_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstCustomers.Items.Count)
                return;

            if (lstCustomers.Items[e.Index] is not CustomerListItemDto c)
                return;

            var g = e.Graphics;
            bool selected = (e.State & DrawItemState.Selected) != 0;

            using (var back = new SolidBrush(Color.White))
                g.FillRectangle(back, e.Bounds);

            g.SmoothingMode = SmoothingMode.AntiAlias;

            var card = new Rectangle(e.Bounds.X + 1, e.Bounds.Y + 3, e.Bounds.Width - 3, e.Bounds.Height - 7);

            using (var path = FloraTheme.RoundedRect(card, 10))
            using (var fill = new SolidBrush(selected ? Color.FromArgb(245, 240, 255) : Color.White))
            using (var pen = new Pen(selected ? FloraTheme.Primary : FloraTheme.Border, selected ? 1.6f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var avatar = new Rectangle(card.X + 12, card.Y + (card.Height - 34) / 2, 34, 34);

            using (var brush = new SolidBrush(FloraTheme.SoftPurple))
                g.FillEllipse(brush, avatar);

            TextRenderer.DrawText(
                g, c.Initials, FloraTheme.CachedBold(8.5F), avatar, FloraTheme.Primary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            const TextFormatFlags flags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

            int tx = avatar.Right + 12;

            TextRenderer.DrawText(
                g, c.FullName, FloraTheme.CachedBold(9.5F),
                new Rectangle(tx, card.Y + 6, card.Right - tx - 10, 20),
                FloraTheme.TextDark, flags);

            TextRenderer.DrawText(
                g, $"{(string.IsNullOrWhiteSpace(c.ContactNumber) ? FloraTheme.Dash : c.ContactNumber)}  {FloraTheme.Bullet}  {c.LoyaltyPoints:N0} pts",
                FloraTheme.CachedRegular(8.5F),
                new Rectangle(tx, card.Y + 27, card.Right - tx - 10, 18),
                FloraTheme.TextMuted, flags);
        }

        private async void BtnRegister_Click(object? sender, EventArgs e)
        {
            using var dialog = new CustomerEditForm(_customerService);

            // Saved, or the number was already on file and the user chose that customer: either way,
            // select them for this sale.
            int? customerId = dialog.ShowDialog(this) == DialogResult.OK
                ? dialog.SavedCustomerId
                : dialog.ExistingCustomerId;

            if (customerId is not int id)
                return;

            var result = await _customerService.GetAllAsync();

            if (this.IsGone())
                return;

            if (result.Success && result.Data != null)
            {
                _customers = result.Data.Where(c => c.IsActive).OrderBy(c => c.FullName).ToList();
                txtCustomerSearch.Clear();
                FillCustomerList();
                SelectCustomer(id);
            }
        }

        // =========================================================
        // ITEMS / CART
        // =========================================================

        private void BuildProductTiles()
        {
            flowProducts.SuspendLayout();
            flowProducts.Controls.Clear();
            _tiles.Clear();

            foreach (var product in _products)
            {
                var p = product;

                var tile = new ProductTile
                {
                    DisplayName = p.ProductName,
                    Price = p.UnitPrice,
                    Size = new Size(282, 58),
                    Margin = new Padding(0, 0, 10, 8)
                };

                tile.Click += (_, _) => AddToCart(p);

                _tiles[p.ProductId] = tile;
                flowProducts.Controls.Add(tile);
            }

            flowProducts.ResumeLayout();
        }

        private void AddToCart(ProductDto product)
        {
            var line = _cart.FirstOrDefault(l => l.Product.ProductId == product.ProductId);

            if (line == null)
                _cart.Add(new CartLine { Product = product, Quantity = 1 });
            else if (line.Quantity < 999)
                line.Quantity++;

            RefreshCart();
        }

        private void GridCart_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (gridCart.Rows[e.RowIndex].Tag is not CartLine line)
                return;

            switch (gridCart.Columns[e.ColumnIndex].Name)
            {
                case "colPlus":
                    if (line.Quantity < 999)
                        line.Quantity++;
                    break;

                case "colMinus":
                    line.Quantity--;
                    if (line.Quantity <= 0)
                        _cart.Remove(line);
                    break;

                case "colRemove":
                    _cart.Remove(line);
                    break;

                default:
                    return;
            }

            RefreshCart();
        }

        private void RefreshCart()
        {
            gridCart.Rows.Clear();

            foreach (var line in _cart)
            {
                int index = gridCart.Rows.Add(
                    line.Product.ProductName,
                    line.Quantity,
                    FloraTheme.Money(line.Product.UnitPrice * line.Quantity));

                gridCart.Rows[index].Tag = line;
            }

            gridCart.ClearSelection();

            foreach (var pair in _tiles)
            {
                var line = _cart.FirstOrDefault(l => l.Product.ProductId == pair.Key);
                pair.Value.Quantity = line?.Quantity ?? 0;
                pair.Value.Invalidate();
            }

            UpdateRedeemLimit();   // a smaller cart can lower how many points may be used
            RefreshSummary();
        }

        // =========================================================
        // STEPS
        // =========================================================

        private void GoToStep(int step)
        {
            _step = step;

            pageCustomer.Visible = step == 0;
            pageItems.Visible = step == 1;
            pagePayment.Visible = step == 2;
            pageLoyalty.Visible = step == 3;
            pageConfirm.Visible = step == 4;

            steps.Current = step;
            lblStepTitle.Text = $"Step {step + 1}: {StepNames[step]}";

            btnBack.Text = step == 0 ? "Cancel" : "Back";
            btnNext.Text = step == 4 ? "Complete Sale" : "Continue";

            if (step == 4)
            {
                btnNext.BackColor = FloraTheme.Success;
                btnNext.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 120, 75);
            }
            else
            {
                FloraTheme.StylePrimary(btnNext);
            }

            if (step == 2) UpdatePaymentHint();
            if (step == 3) { RefreshLoyalty(); RefreshDiscount(); }
            if (step == 4) BuildConfirmRows();

            RefreshSummary();
        }

        private void BtnBack_Click(object? sender, EventArgs e)
        {
            if (_step == 0)
            {
                DialogResult = DialogResult.Cancel;
                return;
            }

            GoToStep(_step - 1);
        }

        private async void BtnNext_Click(object? sender, EventArgs e)
        {
            if (!ValidateStep(_step))
                return;

            if (_step < 4)
            {
                GoToStep(_step + 1);
                return;
            }

            await CompleteSaleAsync();
        }

        private bool ValidateStep(int step)
        {
            switch (step)
            {
                case 0:
                    if (_customer == null)
                        return Warn("Please choose a customer, or register a new one.");
                    break;

                case 1:
                    if (_cart.Count == 0)
                        return Warn("Please add at least one product to the order.");
                    break;

                case 2:
                    if (string.IsNullOrEmpty(chipMethod.SelectedValue))
                        return Warn("Please choose a payment method.");

                    if (rbPartial.Checked)
                    {
                        if (!TryParseMoney(txtPartial.Text, out decimal partial) || partial <= 0m)
                            return Warn("Please enter how much the customer pays now.");

                        if (partial >= Subtotal)
                            return Warn("For a partial payment the amount must be less than the total. Choose \"Pay in full\" instead.");
                    }
                    break;

                case 3:
                    if (chkDiscount.Checked)
                    {
                        string text = txtDiscountValue.Text.Replace("%", string.Empty);

                        if (!TryParseMoney(text, out decimal value) || value <= 0m)
                            return Warn("Enter the discount as a number greater than zero, or untick \"Apply a discount\".");

                        if (rbPercent.Checked && value > 100m)
                            return Warn("A percentage discount cannot be more than 100%.");

                        if (!rbPercent.Checked && value > AfterPoints)
                            return Warn($"The discount cannot be more than the order total ({FloraTheme.Money(AfterPoints)}).");

                        if (txtDiscountReason.Text.Trim().Length == 0)
                            return Warn("Please give a reason for the discount. It is recorded with the approval.");
                    }
                    break;

                case 4:
                    if (rbPartial.Checked)
                    {
                        TryParseMoney(txtPartial.Text, out decimal partial);

                        if (partial <= 0m || partial >= Total)
                        {
                            GoToStep(2);
                            return Warn("The partial amount no longer fits the order total (points were redeemed). Please check the amount.");
                        }
                    }
                    break;
            }

            return true;
        }

        private bool Warn(string message)
        {
            MessageBox.Show(this, message, "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        // =========================================================
        // CONFIRM + COMPLETE
        // =========================================================

        /// <summary>One "caption ......... value" line of a summary or receipt (also used by PaymentReceiptForm).</summary>
        internal static void AddRow(Panel parent, ref int y, string caption, string value,
            bool bold = false, Color? valueColor = null, bool separatorBefore = false)
        {
            if (separatorBefore)
            {
                parent.Controls.Add(new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(parent.Width, 1),
                    BackColor = FloraTheme.Border
                });

                y += 10;
            }

            // The caption keeps just the room it needs; the value gets the rest on one line and ends in "..."
            // if still too long (a cart of several items used to wrap onto the divider below).
            Font captionFont = bold ? FloraTheme.Bold(10F) : FloraTheme.Regular(9.5F);
            int captionWidth = TextRenderer.MeasureText(caption, captionFont).Width + 12;
            int valueWidth = parent.Width - captionWidth;

            parent.Controls.Add(new Label
            {
                Text = caption,
                Font = captionFont,
                ForeColor = bold ? FloraTheme.TextDark : FloraTheme.TextMuted,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Size = new Size(captionWidth, 24),
                Location = new Point(0, y)
            });

            parent.Controls.Add(new Label
            {
                Text = value,
                Font = bold ? FloraTheme.Bold(10.5F) : FloraTheme.Regular(9.5F),
                ForeColor = valueColor ?? FloraTheme.TextDark,
                AutoSize = false,
                UseMnemonic = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.TopRight,
                Size = new Size(valueWidth, 24),
                Location = new Point(captionWidth, y)
            });

            y += 30;
        }

        private void BuildConfirmRows()
        {
            pnlConfirm.SuspendLayout();
            pnlConfirm.Controls.Clear();

            int y = 0;
            decimal paid = AmountPaidNow();
            decimal balance = Total - paid;

            AddRow(pnlConfirm, ref y, "Customer", _customer?.FullName ?? FloraTheme.Dash);

            AddRow(pnlConfirm, ref y, "Items",
                string.Join(", ", _cart.Select(l => $"{l.Quantity}{FloraTheme.Times} {l.Product.ProductName}")));

            AddRow(pnlConfirm, ref y, "Subtotal", FloraTheme.Money(Subtotal), separatorBefore: true);

            if (PointsToRedeem > 0)
            {
                AddRow(pnlConfirm, ref y, $"Points redemption ({PointsToRedeem:N0} pts)",
                    "-" + FloraTheme.Money(PointsToRedeem), valueColor: FloraTheme.Primary);
            }

            if (ManualDiscount > 0m)
            {
                string code = txtDiscountCode.Text.Trim();
                AddRow(pnlConfirm, ref y,
                    $"Discount ({DiscountLabel}{(code.Length > 0 ? ", " + code.ToUpperInvariant() : "")})" +
                    (NeedsApproval ? "  – needs approval" : ""),
                    "-" + FloraTheme.Money(ManualDiscount),
                    valueColor: NeedsApproval ? FloraTheme.Warning : FloraTheme.Primary);
            }

            AddRow(pnlConfirm, ref y, "Total", FloraTheme.Money(Total), bold: true);

            AddRow(pnlConfirm, ref y, "Payment method", chipMethod.SelectedValue, separatorBefore: true);
            AddRow(pnlConfirm, ref y, "Amount paid now", FloraTheme.Money(paid), valueColor: FloraTheme.Success);

            if (balance > 0m)
                AddRow(pnlConfirm, ref y, "Balance (unpaid)", FloraTheme.Money(balance), valueColor: FloraTheme.Warning);

            AddRow(pnlConfirm, ref y, "Loyalty points earned", $"+{PointsEarned} pts", valueColor: FloraTheme.Primary);

            y += 8;

            pnlConfirm.Controls.Add(new Label
            {
                Text = _session.Has(Feature.Branching)
                    ? $"Staff: {_session.FullName}  {FloraTheme.Bullet}  {_session.SaleBranchName}  {FloraTheme.Bullet}  {DateTime.Now:MMMM d, yyyy}"
                    : $"Staff: {_session.FullName}  {FloraTheme.Bullet}  {DateTime.Now:MMMM d, yyyy}",
                ForeColor = FloraTheme.TextMuted,
                Font = FloraTheme.Regular(8.5F),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(0, y)
            });

            pnlConfirm.ResumeLayout();
        }

        private async Task CompleteSaleAsync()
        {
            if (_customer == null)
                return;

            var request = new CreateSaleRequest
            {
                CustomerId = _customer.CustomerId,
                PaymentMethod = chipMethod.SelectedValue,
                AmountPaid = AmountPaidNow(),
                PointsToRedeem = PointsToRedeem,
                BranchId = _session.ViewBranchId,   // the branch picked in the header; null = user's own branch
                Items = _cart
                    .Select(l => new CreateSaleItemRequest { ProductId = l.Product.ProductId, Quantity = l.Quantity })
                    .ToList()
            };

            if (ManualDiscount > 0m)
            {
                request.DiscountType = rbPercent.Checked ? "Percent" : "Amount";
                request.DiscountValue = DiscountValue;
                request.DiscountCode = txtDiscountCode.Text.Trim();
                request.DiscountReason = txtDiscountReason.Text.Trim();
            }

            btnNext.Enabled = false;
            btnBack.Enabled = false;
            UseWaitCursor = true;

            try
            {
                ApiResult<SaleReceiptDto> result;
                string? approvalError = null;

                // A Florist's discount needs a Manager/Owner sign-in; ask again (with the reason) if it is refused.
                while (true)
                {
                    if (NeedsApproval)
                    {
                        UseWaitCursor = false;

                        using var approval = new ApproveDiscountForm(
                            _customer.FullName, DiscountLabel, ManualDiscount, request.DiscountReason ?? string.Empty, approvalError);

                        if (approval.ShowDialog(this) != DialogResult.OK)
                            return;   // cancelled: stay on the confirm step

                        request.ApproverUsername = approval.Username;
                        request.ApproverPassword = approval.Password;
                        UseWaitCursor = true;
                    }

                    result = await _salesService.CreateAsync(request);

                  if (this.IsGone())
                      return;

                    // 403 from creating a sale means the approval was refused (wrong sign-in, not allowed, ...).
                    if (!result.Success && NeedsApproval && result.StatusCode == System.Net.HttpStatusCode.Forbidden)
                    {
                        approvalError = result.Message;
                        continue;
                    }

                    break;
                }

                if (!result.Success || result.Data == null)
                {
                    MessageBox.Show(
                        this,
                        string.IsNullOrWhiteSpace(result.Message) ? "The sale could not be saved." : result.Message,
                        "Unable to complete sale",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);

                    return;
                }

                _receipt = result.Data;
                SaleCompleted = true;
                ShowDone();
            }
            finally
            {
                if (!this.IsGone())
                {
                    btnNext.Enabled = true;
                    btnBack.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private void ShowDone()
        {
            if (_receipt == null)
                return;

            pageCustomer.Visible = false;
            pageItems.Visible = false;
            pagePayment.Visible = false;
            pageLoyalty.Visible = false;
            pageConfirm.Visible = false;
            pageDone.Visible = true;

            steps.Current = 5;
            lblStepTitle.Text = "Done";

            btnBack.Visible = false;
            btnNext.Visible = false;
            btnDone.Visible = true;
            btnPrint.Visible = true;

            pnlReceipt.Controls.Clear();

            int y = 0;
            var r = _receipt;

            AddRow(pnlReceipt, ref y, "Customer", r.CustomerName);
            AddRow(pnlReceipt, ref y, "Items", r.Lines.Sum(l => l.Quantity).ToString());

            if (r.ManualDiscount > 0m)
            {
                AddRow(pnlReceipt, ref y,
                    $"Discount{(string.IsNullOrEmpty(r.DiscountCode) ? "" : $" ({r.DiscountCode})")}, approved by {r.DiscountApprovedBy}",
                    "-" + FloraTheme.Money(r.ManualDiscount), valueColor: FloraTheme.Primary);
            }

            AddRow(pnlReceipt, ref y, "Total", FloraTheme.Money(r.TotalAmount), bold: true);
            AddRow(pnlReceipt, ref y, "Amount paid", FloraTheme.Money(r.AmountPaid), valueColor: FloraTheme.Success);

            if (r.RemainingBalance > 0m)
                AddRow(pnlReceipt, ref y, "Balance", FloraTheme.Money(r.RemainingBalance), valueColor: FloraTheme.Warning);

            AddRow(pnlReceipt, ref y, "Points earned", $"+{r.PointsEarned} pts", valueColor: FloraTheme.Primary);
            AddRow(pnlReceipt, ref y, "Points balance", $"{r.NewPointsBalance:N0} pts");
            AddRow(pnlReceipt, ref y, "Transaction ID", r.Reference);
        }

        // =========================================================
        // ORDER SUMMARY (right card)
        // =========================================================

        private void RefreshSummary()
        {
            pnlSummaryBody.SuspendLayout();
            pnlSummaryBody.Controls.Clear();

            int y = 0;

            if (_customer != null)
            {
                var chip = new CardPanel
                {
                    Location = new Point(0, y),
                    Size = new Size(pnlSummaryBody.Width, 54),
                    FillColor = Color.FromArgb(245, 240, 255),
                    BorderColor = Color.FromArgb(229, 222, 252),
                    CornerColor = Color.White,
                    Radius = 10
                };

                chip.Controls.Add(new Label
                {
                    Text = _customer.FullName,
                    Font = FloraTheme.Bold(9.5F),
                    ForeColor = FloraTheme.Primary,
                    BackColor = Color.Transparent,
                    AutoSize = false,
                    AutoEllipsis = true,
                    UseMnemonic = false,
                    Size = new Size(chip.Width - 24, 20),
                    Location = new Point(12, 8)
                });

                chip.Controls.Add(new Label
                {
                    Text = $"{_customer.LoyaltyPoints:N0} pts balance",
                    Font = FloraTheme.Regular(8.5F),
                    ForeColor = FloraTheme.Primary,
                    BackColor = Color.Transparent,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(12, 29)
                });

                pnlSummaryBody.Controls.Add(chip);
                y += 68;
            }
            else
            {
                pnlSummaryBody.Controls.Add(new Label
                {
                    Text = "No customer selected",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = true,
                    UseMnemonic = false,
                    Location = new Point(0, y)
                });

                y += 34;
            }

            if (_cart.Count == 0)
            {
                pnlSummaryBody.Controls.Add(new Label
                {
                    Text = "No items added",
                    ForeColor = FloraTheme.TextMuted,
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleCenter,
                    UseMnemonic = false,
                    Size = new Size(pnlSummaryBody.Width, 40),
                    Location = new Point(0, y + 10)
                });
            }
            else
            {
                foreach (var line in _cart.Take(9))
                {
                    AddRow(pnlSummaryBody, ref y,
                        $"{line.Quantity}{FloraTheme.Times} {line.Product.ProductName}",
                        FloraTheme.Money(line.Product.UnitPrice * line.Quantity));
                }

                if (_cart.Count > 9)
                {
                    pnlSummaryBody.Controls.Add(new Label
                    {
                        Text = $"+ {_cart.Count - 9} more item(s)",
                        ForeColor = FloraTheme.TextMuted,
                        AutoSize = true,
                        UseMnemonic = false,
                        Location = new Point(0, y)
                    });

                    y += 26;
                }

                AddRow(pnlSummaryBody, ref y, "Subtotal", FloraTheme.Money(Subtotal), separatorBefore: true);

                if (PointsToRedeem > 0)
                {
                    AddRow(pnlSummaryBody, ref y, "Points redemption",
                        "-" + FloraTheme.Money(PointsToRedeem), valueColor: FloraTheme.Primary);
                }

                if (ManualDiscount > 0m)
                {
                    AddRow(pnlSummaryBody, ref y, $"Discount ({DiscountLabel})",
                        "-" + FloraTheme.Money(ManualDiscount), valueColor: FloraTheme.Primary);
                }

                AddRow(pnlSummaryBody, ref y, "Total", FloraTheme.Money(Total), bold: true, valueColor: FloraTheme.Primary);
            }

            pnlSummaryBody.ResumeLayout();
        }

        // =========================================================
        // PRINT RECEIPT
        // =========================================================

        private void PrintReceipt()
        {
            if (_receipt == null)
                return;

            var receipt = _receipt;
            var document = new PrintDocument();

            document.PrintPage += (_, e) =>
            {
                var g = e.Graphics;
                if (g == null)
                    return;

                using var title = new Font("Georgia", 16F, FontStyle.Bold);
                using var bold = new Font("Segoe UI", 10F, FontStyle.Bold);
                using var normal = new Font("Segoe UI", 10F);
                using var small = new Font("Segoe UI", 8.5F);

                float x = 60;
                float y = 60;

                // The customer's receipt carries the shop's own name, not the CRM's.
                string shopName = string.IsNullOrWhiteSpace(_session.TenantName) ? "Official Receipt" : _session.TenantName;

                g.DrawString(shopName, title, Brushes.Black, x, y);
                y += 34;
                g.DrawString("Official Receipt", bold, Brushes.Black, x, y);
                y += 26;
                g.DrawString($"{receipt.Reference}    {receipt.TransactionDate.ToLocalTime():MMMM d, yyyy h:mm tt}", small, Brushes.Gray, x, y);
                y += 22;
                g.DrawString($"Customer: {receipt.CustomerName}", normal, Brushes.Black, x, y);
                y += 30;

                foreach (var line in receipt.Lines)
                {
                    g.DrawString($"{line.Quantity}{FloraTheme.Times} {line.Name}", normal, Brushes.Black, x, y);
                    g.DrawString(FloraTheme.Money(line.Subtotal), normal, Brushes.Black, x + 380, y);
                    y += 22;
                }

                y += 8;
                g.DrawLine(Pens.Gray, x, y, x + 470, y);
                y += 10;

                void Row(string caption, string value, Font font)
                {
                    g.DrawString(caption, font, Brushes.Black, x, y);
                    g.DrawString(value, font, Brushes.Black, x + 380, y);
                    y += 22;
                }

                Row("Subtotal", FloraTheme.Money(receipt.Subtotal), normal);

                if (receipt.PointsDiscount > 0m)
                    Row("Points redemption", "-" + FloraTheme.Money(receipt.PointsDiscount), normal);

                if (receipt.ManualDiscount > 0m)
                    Row(string.IsNullOrEmpty(receipt.DiscountCode) ? "Discount" : $"Discount ({receipt.DiscountCode})",
                        "-" + FloraTheme.Money(receipt.ManualDiscount), normal);

                Row("Total", FloraTheme.Money(receipt.TotalAmount), bold);
                Row($"Paid ({receipt.PaymentMethod})", FloraTheme.Money(receipt.AmountPaid), normal);

                if (receipt.RemainingBalance > 0m)
                    Row("Balance", FloraTheme.Money(receipt.RemainingBalance), bold);

                y += 10;
                g.DrawString($"Points earned: +{receipt.PointsEarned}    Points balance: {receipt.NewPointsBalance:N0}", small, Brushes.Gray, x, y);
                y += 22;
                g.DrawString($"Served by {_session.FullName}. Thank you for shopping with {shopName}!", small, Brushes.Gray, x, y);

                e.HasMorePages = false;
            };

            using var preview = new PrintPreviewDialog
            {
                Document = document,
                Width = 820,
                Height = 720
            };

            preview.ShowDialog(this);
        }
    }
}
