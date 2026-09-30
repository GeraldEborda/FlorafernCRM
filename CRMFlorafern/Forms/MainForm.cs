using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.Services;
using CRMFlorafern.Session;
using CRMFlorafern.Theme;

namespace CRMFlorafern.Forms
{
    /// <summary>
    /// Application shell: header with logo + user, role-based sidebar, content area.
    /// </summary>
    public class MainForm : Form
    {
        private readonly ApiClient _api;
        private readonly SessionContext _session;

        private readonly Panel pnlHeader = new();
        private readonly Panel pnlSidebar = new();
        private readonly Panel pnlContent = new();
        private readonly FlowLayoutPanel flpMenu = new();
        private readonly NavButton btnSignOut = new("Sign Out", IconKind.SignOut);

        private NavButton? activeButton;

        // Enterprise Owner/Manager: which branch Dashboard, Sales, BI and Reports show.
        private readonly ComboBox cmbBranch = new();
        private bool _fillingBranches;

        /// <summary>True when the user chose Sign Out (Program.cs then shows the login again).</summary>
        public bool SignedOut { get; private set; }

        // -----------------------------------------------------
        // MENUS (grouped like the prototype: MAIN / MARKETING / ADMIN)
        // -----------------------------------------------------

        private const string SecMain = "MAIN";
        private const string SecMarketing = "MARKETING";
        private const string SecAdmin = "ADMIN";
        private const string SecAccount = "ACCOUNT";   // Florists: they have no ADMIN section

        private static readonly (string? Section, string Label, IconKind Icon)[] SuperAdminItems =
        {
            (null, "Platform Dashboard", IconKind.Home),
            (null, "Shops", IconKind.Store),
            (null, "Subscriptions", IconKind.Card),
            (null, "Platform BI", IconKind.Trend),
            (null, "Platform Reports", IconKind.Chart),
            (null, "Audit Logs", IconKind.Clipboard),
            (null, "Terms & Conditions", IconKind.File),
            (null, "Settings", IconKind.Gear)
        };

        private static readonly (string? Section, string Label, IconKind Icon)[] OwnerItems =
        {
            (SecMain, "Dashboard", IconKind.Home),
            (SecMain, "Business Intelligence", IconKind.Trend),
            (SecMain, "Customers", IconKind.Users),
            (SecMain, "Feedback & Inquiries", IconKind.Clipboard),
            (SecMain, "Sales Transactions", IconKind.Receipt),
            (SecMain, "Products", IconKind.Store),
            (SecMain, "Occasions & Reminders", IconKind.Calendar),
            (SecMarketing, "Loyalty & Rewards", IconKind.Star),
            (SecMarketing, "Marketing Campaigns", IconKind.Megaphone),
            (SecMarketing, "Credit & Balances", IconKind.Card),
            (SecMarketing, "Notifications", IconKind.Bell),
            (SecAdmin, "Reports", IconKind.Chart),
            (SecAdmin, "Branches", IconKind.Store),
            (SecAdmin, "Users", IconKind.Users),
            (SecAdmin, "Audit Logs", IconKind.Clipboard),
            (SecAdmin, "Subscription", IconKind.Card),
            (SecAdmin, "Terms & Conditions", IconKind.File),
            (SecAdmin, "Settings", IconKind.Gear)
        };

        private static readonly (string? Section, string Label, IconKind Icon)[] ManagerItems =
        {
            (SecMain, "Dashboard", IconKind.Home),
            (SecMain, "Business Intelligence", IconKind.Trend),
            (SecMain, "Customers", IconKind.Users),
            (SecMain, "Feedback & Inquiries", IconKind.Clipboard),
            (SecMain, "Sales Transactions", IconKind.Receipt),
            (SecMain, "Products", IconKind.Store),
            (SecMain, "Occasions & Reminders", IconKind.Calendar),
            (SecMarketing, "Loyalty & Rewards", IconKind.Star),
            (SecMarketing, "Marketing Campaigns", IconKind.Megaphone),
            (SecMarketing, "Credit & Balances", IconKind.Card),
            (SecMarketing, "Notifications", IconKind.Bell),
            (SecAdmin, "Reports", IconKind.Chart),
            (SecAdmin, "Branches", IconKind.Store),
            (SecAdmin, "Users", IconKind.Users),
            (SecAdmin, "Terms & Conditions", IconKind.File),
            (SecAdmin, "Settings", IconKind.Gear)
        };

        private static readonly (string? Section, string Label, IconKind Icon)[] FloristItems =
        {
            (SecMain, "Dashboard", IconKind.Home),
            (SecMain, "Customers", IconKind.Users),
            (SecMain, "Feedback & Inquiries", IconKind.Clipboard),
            (SecMain, "Sales Transactions", IconKind.Receipt),
            (SecMain, "Occasions & Reminders", IconKind.Calendar),
            (SecMarketing, "Loyalty & Rewards", IconKind.Star),
            (SecMarketing, "Credit & Balances", IconKind.Card),
            (SecMarketing, "Notifications", IconKind.Bell),
            (SecAccount, "Terms & Conditions", IconKind.File),
            (SecAccount, "Settings", IconKind.Gear)
        };

        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public MainForm(ApiClient api, SessionContext session)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _session = session ?? throw new ArgumentNullException(nameof(session));

            Text = _session.IsSuperAdmin
                ? $"Florafern CRM \u2014 {_session.FullName} (Super Admin)"
                : $"Florafern CRM \u2014 {ShopLabel()} \u2014 {_session.FullName} ({_session.Role})";
            Icon = Branding.AppIcon;

            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1280, 800);
            MinimumSize = new Size(1100, 700);
            // Wide grids (Customers, Credit & Balances) need more than 1280px to show every column without
            // scrolling, and at 125% scaling there is room for it once the window fills the screen.
            WindowState = FormWindowState.Maximized;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);

            InitializeLayout();

            Load += MainForm_Load;

            // A 401 anywhere (API restarted, session expired, password changed or reset) ends this session.
            ApiCall.ResetSessionEnded();
            ApiCall.SessionEnded += ApiCall_SessionEnded;
            FormClosed += (_, _) => ApiCall.SessionEnded -= ApiCall_SessionEnded;

            // The plan can change while the app is open (the Super Admin upgrades the shop): check again
            // when a call is refused by the plan, and when the window becomes active - at most once a minute.
            if (!_session.IsSuperAdmin)
            {
                ApiCall.PlanLocked += ApiCall_PlanLocked;
                FormClosed += (_, _) => ApiCall.PlanLocked -= ApiCall_PlanLocked;
                Activated += (_, _) => _ = RefreshPlanAsync();
            }
        }

        // =========================================================
        // PLAN REFRESH
        // =========================================================

        private static readonly TimeSpan PlanCheckInterval = TimeSpan.FromMinutes(1);
        private DateTime _lastPlanCheckUtc = DateTime.MinValue;
        private bool _checkingPlan;
        private PillLabel? _tierPill;

        private void ApiCall_PlanLocked(object? sender, EventArgs e)
        {
            if (!IsDisposed)
                BeginInvoke(() => _ = RefreshPlanAsync());
        }

        /// <summary>
        /// Reloads the shop's plan and features (api/auth/me). When they changed, the sidebar is rebuilt (new
        /// modules appear, removed ones disappear) and the plan badge follows at once - no need to sign out
        /// and in again. An open screen that is no longer in the plan is replaced by the Dashboard.
        /// </summary>
        private async Task RefreshPlanAsync()
        {
            if (_checkingPlan || IsDisposed || DateTime.UtcNow - _lastPlanCheckUtc < PlanCheckInterval)
                return;

            _checkingPlan = true;
            _lastPlanCheckUtc = DateTime.UtcNow;

            try
            {
                var result = await _api.GetMeAsync();
                if (!result.Success || result.Data is not LoginResponse me || IsDisposed)
                    return;

                var features = SessionContext.ParseFeatures(me.Features);
                SubscriptionTier? tier = Enum.TryParse(me.Tier, out SubscriptionTier t) ? t : null;

                if (tier == _session.Tier && features.SetEquals(_session.Features))
                    return;

                string? openLabel = activeButton?.Text;

                _session.Tier = tier;
                _session.Features = features;

                if (_tierPill != null && tier is SubscriptionTier newTier)
                {
                    (Color fill, Color fore) = TierColors(newTier);
                    _tierPill.SetPill(newTier.ToString(), fill, fore);
                }

                BuildMenu();

                // The open screen is still in the plan: it stays as it is, just highlighted again.
                if (openLabel != null && FindMenuButton(openLabel) is NavButton same)
                {
                    SetActiveButton(same);
                    return;
                }

                // Otherwise back to the Dashboard. Close the screen's dialogs first (Edit Branch, New Campaign...)
                // so none is left open over a screen that is gone.
                foreach (Form form in Application.OpenForms.Cast<Form>().Where(f => f != this && f.TopLevel).ToList())
                    form.Close();

                if (flpMenu.Controls.OfType<NavButton>().FirstOrDefault() is NavButton first)
                {
                    SetActiveButton(first);
                    LoadModule(first.Text);
                }

                if (openLabel != null)
                {
                    MessageBox.Show(
                        this,
                        $"{openLabel} is no longer part of your shop's plan, so you are back on the Dashboard.",
                        "Plan changed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            finally
            {
                _checkingPlan = false;
            }
        }

        // =========================================================
        // LAYOUT
        // =========================================================

        private void InitializeLayout()
        {
            SuspendLayout();

            BuildHeader();
            BuildSidebar();

            pnlContent.Dock = DockStyle.Fill;
            pnlContent.BackColor = FloraTheme.SoftBackground;
            pnlContent.Padding = new Padding(24, 20, 24, 16);

            // Docking: first added = docked last (Fill), header docked first.
            Controls.Add(pnlContent);
            Controls.Add(pnlSidebar);
            Controls.Add(pnlHeader);

            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildHeader()
        {
            pnlHeader.Dock = DockStyle.Top;
            pnlHeader.Height = 64;
            pnlHeader.BackColor = Color.White;

            pnlHeader.Paint += (_, e) =>
            {
                using var pen = new Pen(FloraTheme.Border);
                e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };

            // ---- Brand (lotus logo + name) ----

            var logoBox = new PictureBox
            {
                Image = Branding.LogoAt(72),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(38, 38),
                Location = new Point(22, 13),
                BackColor = Color.Transparent
            };

            var lblBrand = new Label
            {
                Text = "Florafern",
                Font = FloraTheme.Heading(14F),
                ForeColor = FloraTheme.Primary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(66, 9)
            };

            var lblBrandSub = new Label
            {
                // The signed-in shop, so users of several shops can tell them apart.
                Text = _session.IsSuperAdmin || string.IsNullOrEmpty(_session.TenantName)
                    ? "CRM"
                    : $"CRM  ·  {ShopLabel()}",
                Font = FloraTheme.Regular(8F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(68, 36)
            };

            pnlHeader.Controls.Add(logoBox);
            pnlHeader.Controls.Add(lblBrand);
            pnlHeader.Controls.Add(lblBrandSub);

            // ---- User chip (avatar + name + role pill) ----

            var pnlUser = new Panel
            {
                Dock = DockStyle.Right,
                Width = 270,
                BackColor = Color.White
            };

            var avatar = new Panel
            {
                Size = new Size(38, 38),
                Location = new Point(14, 13),
                BackColor = Color.White
            };

            avatar.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var brush = new SolidBrush(FloraTheme.Primary))
                    g.FillEllipse(brush, 0, 0, avatar.Width - 1, avatar.Height - 1);

                TextRenderer.DrawText(
                    g,
                    InitialsOf(_session.FullName),
                    FloraTheme.CachedBold(9.5F),
                    avatar.ClientRectangle,
                    Color.White,
                    TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
            };

            var lblUserName = new Label
            {
                Text = _session.FullName,
                Font = FloraTheme.Bold(9F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Size = new Size(190, 18),
                Location = new Point(60, 12)
            };

            var pill = new PillLabel
            {
                Location = new Point(60, 33),
                Height = 20
            };

            (Color fill, Color fore) = RoleColors(_session.Role);
            pill.SetPill(RoleLabel(_session.Role), fill, fore);

            pnlUser.Controls.Add(avatar);
            pnlUser.Controls.Add(lblUserName);
            pnlUser.Controls.Add(pill);

            // The shop's plan, next to the role.
            if (_session.Tier is SubscriptionTier tier)
            {
                var tierPill = new PillLabel
                {
                    Location = new Point(pill.Right + 6, 33),
                    Height = 20
                };

                (Color tierFill, Color tierFore) = TierColors(tier);
                tierPill.SetPill(tier.ToString(), tierFill, tierFore);
                pnlUser.Controls.Add(tierPill);
                _tierPill = tierPill;   // updated by RefreshPlanAsync when the plan changes
            }

            // Added before the user chip so it docks to the chip's left.
            if (_session.CanChooseBranch)
                pnlHeader.Controls.Add(BuildBranchPicker());

            pnlHeader.Controls.Add(pnlUser);
        }

        private Panel BuildBranchPicker()
        {
            var host = new Panel
            {
                Dock = DockStyle.Right,
                Width = 230,
                BackColor = Color.White
            };

            host.Controls.Add(new Label
            {
                Text = "VIEWING BRANCH",
                Font = FloraTheme.Bold(7F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(10, 9)
            });

            cmbBranch.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbBranch.FlatStyle = FlatStyle.Flat;
            cmbBranch.BackColor = Color.White;
            cmbBranch.Font = FloraTheme.Regular(9.5F);
            cmbBranch.DisplayMember = nameof(BranchDto.Name);
            cmbBranch.Location = new Point(10, 27);
            cmbBranch.Width = 205;
            cmbBranch.SelectedIndexChanged += CmbBranch_SelectedIndexChanged;
            host.Controls.Add(cmbBranch);

            return host;
        }

        /// <summary>Fills the branch picker: "All branches" plus every active branch.</summary>
        private async Task LoadBranchPickerAsync()
        {
            var result = await new BranchService(_api).GetAllAsync();
            if (!result.Success || result.Data == null)
                return;   // the picker just stays empty; every screen still shows all branches

            _fillingBranches = true;
            try
            {
                cmbBranch.Items.Clear();
                cmbBranch.Items.Add(new BranchDto { BranchId = 0, Name = "All branches" });

                foreach (var b in result.Data.Where(b => b.IsActive))
                    cmbBranch.Items.Add(b);

                int selected = cmbBranch.Items.Cast<BranchDto>()
                    .ToList()
                    .FindIndex(b => b.BranchId == (_session.ViewBranchId ?? 0));

                cmbBranch.SelectedIndex = Math.Max(0, selected);
            }
            finally
            {
                _fillingBranches = false;
            }
        }

        private void CmbBranch_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_fillingBranches || cmbBranch.SelectedItem is not BranchDto branch)
                return;

            _session.ViewBranchId = branch.BranchId == 0 ? null : branch.BranchId;
            _session.ViewBranchName = branch.BranchId == 0 ? string.Empty : branch.Name;

            // Reload the open screen so it shows the chosen branch.
            if (activeButton != null)
                LoadModule(activeButton.Text);
        }

        private void BuildSidebar()
        {
            pnlSidebar.Dock = DockStyle.Left;
            pnlSidebar.Width = 232;
            pnlSidebar.BackColor = Color.White;

            pnlSidebar.Paint += (_, e) =>
            {
                using var pen = new Pen(FloraTheme.Border);
                e.Graphics.DrawLine(pen, pnlSidebar.Width - 1, 0, pnlSidebar.Width - 1, pnlSidebar.Height);
            };

            flpMenu.Dock = DockStyle.Fill;
            flpMenu.FlowDirection = FlowDirection.TopDown;
            flpMenu.WrapContents = false;
            flpMenu.AutoScroll = true;
            flpMenu.Padding = new Padding(10, 10, 10, 8);
            flpMenu.BackColor = Color.White;

            btnSignOut.Click += BtnSignOut_Click;

            var signOutHost = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                Padding = new Padding(10, 6, 10, 10),
                BackColor = Color.White
            };
            btnSignOut.Dock = DockStyle.Fill;
            signOutHost.Controls.Add(btnSignOut);

            // Fill first (docked last), Sign Out afterwards (docked first, at the bottom).
            pnlSidebar.Controls.Add(flpMenu);
            pnlSidebar.Controls.Add(signOutHost);
        }

        // =========================================================
        // MENU
        // =========================================================

        private void MainForm_Load(object? sender, EventArgs e)
        {
            BuildMenu();

            if (flpMenu.Controls.OfType<NavButton>().FirstOrDefault() is NavButton first)
            {
                SetActiveButton(first);
                LoadModule(first.Text);
            }

            if (_session.CanChooseBranch)
                _ = LoadBranchPickerAsync();
        }

        /// <summary>
        /// Fills the sidebar with the role's menu, leaving out the modules the shop's plan does not include.
        /// A section caption is only added together with its first visible item, so a section with nothing
        /// left in it does not show at all. Called again when the plan changes; no item is active afterwards.
        /// </summary>
        private void BuildMenu()
        {
            string? lastSection = null;

            flpMenu.SuspendLayout();

            // Dispose the old items (copy the list first: Dispose removes them from Controls).
            foreach (Control control in flpMenu.Controls.Cast<Control>().ToList())
                control.Dispose();

            flpMenu.Controls.Clear();
            activeButton = null;

            foreach (var (section, label, icon) in GetMenuFor(_session.Role))
            {
                if (_session.IsModuleLocked(label))
                    continue;

                if (section != null && section != lastSection)
                {
                    flpMenu.Controls.Add(CreateSectionLabel(section));
                    lastSection = section;
                }

                flpMenu.Controls.Add(CreateMenuButton(label, icon));
            }

            FitSidebarToLabels();
            flpMenu.ResumeLayout();
        }

        private NavButton? FindMenuButton(string label) =>
            flpMenu.Controls.OfType<NavButton>().FirstOrDefault(b => b.Text == label);

        private static (string? Section, string Label, IconKind Icon)[] GetMenuFor(string role)
        {
            return role switch
            {
                "SuperAdmin" => SuperAdminItems,
                "Owner" => OwnerItems,
                "Manager" => ManagerItems,
                "Florist" => FloristItems,
                _ => FloristItems
            };
        }

        /// <summary>
        /// Widens the sidebar so the longest menu label fits in full. Text grows with the Windows display
        /// scale (125%, 150%...) while the old fixed 190px buttons did not, which cut labels off with "...".
        /// Measured in bold, because the active item is drawn bold.
        /// </summary>
        private void FitSidebarToLabels()
        {
            const int iconArea = 44, dotArea = 22, breathingRoom = 8;

            var buttons = flpMenu.Controls.OfType<NavButton>().ToList();
            if (buttons.Count == 0)
                return;

            int longest = buttons.Max(b => TextRenderer.MeasureText(b.Text, FloraTheme.CachedBold(9.5F), Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width);

            int buttonWidth = Math.Max(190, longest + iconArea + dotArea + breathingRoom);

            foreach (Control c in flpMenu.Controls)
                c.Width = buttonWidth;   // menu items and section captions

            // Menu padding (10 + 10), room for a scrollbar, and a small margin - as the original 232 = 190 + 42.
            pnlSidebar.Width = buttonWidth + 42;
        }

        private static Label CreateSectionLabel(string text)
        {
            return new Label
            {
                Text = text,
                Font = FloraTheme.Bold(7.5F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                UseMnemonic = false,
                Size = new Size(190, 22),
                Margin = new Padding(8, 12, 0, 2),
                TextAlign = ContentAlignment.BottomLeft
            };
        }

        private NavButton CreateMenuButton(string label, IconKind icon)
        {
            var btn = new NavButton(label, icon)
            {
                Size = new Size(190, 36),
                Margin = new Padding(0, 1, 0, 1)
            };

            btn.Click += (_, _) =>
            {
                SetActiveButton(btn);
                LoadModule(label);
            };

            return btn;
        }

        private void SetActiveButton(NavButton button)
        {
            if (activeButton != null)
                activeButton.Active = false;

            button.Active = true;
            activeButton = button;
        }

        /// <summary>
        /// For links inside a module (dashboard tiles, BI cards): switch modules after the click has finished.
        /// Switching disposes the current module, which must not happen while its own click handler is running.
        /// </summary>
        private void OpenModuleLater(string label) => BeginInvoke(() => SelectMenuItem(label));

        /// <summary>
        /// Switches to the sidebar item with this exact label. Does nothing if the sidebar has no such item
        /// (not in this role's menu, or not in the shop's plan).
        /// </summary>
        private void SelectMenuItem(string label)
        {
            if (FindMenuButton(label) is NavButton button)
            {
                SetActiveButton(button);
                LoadModule(label);
            }
        }

        // =========================================================
        // MODULES
        // =========================================================

        private void LoadModule(string label)
        {
            pnlContent.SuspendLayout();

            try
            {
                // Dispose the current module (copy the list first: Dispose removes it from Controls).
                foreach (Control control in pnlContent.Controls.Cast<Control>().ToList())
                    control.Dispose();

                pnlContent.Controls.Clear();

                Form module;

                switch (label)
                {
                    case "Platform Dashboard":
                        {
                            var platform = new PlatformDashboardForm(_api);
                            platform.NavigateToModule += OpenModuleLater;
                            module = platform;
                            break;
                        }

                    case "Shops":
                        module = new ShopsForm(_api);
                        break;

                    case "Subscriptions":
                        module = new SubscriptionsForm(_api);
                        break;

                    case "Platform BI":
                        module = new PlatformBiForm(_api);
                        break;

                    case "Platform Reports":
                        module = new PlatformReportsForm(_api, _session);
                        break;

                    case "Dashboard":
                        {
                            var dashboard = new DashboardForm(_api, _session);
                            dashboard.NavigateToModule += OpenModuleLater;
                            module = dashboard;
                            break;
                        }

                    case "Customers":
                        {
                            var customers = new CustomersForm(_api, _session);

                            // "+ Sale" on a customer opens the New Sale screen for that customer.
                            customers.NewSaleRequested += c =>
                            {
                                using var dialog = new NewSaleForm(_api, _session, c.CustomerId);
                                dialog.ShowDialog(this);

                                if (dialog.SaleCompleted)
                                    _ = customers.ReloadAsync();
                            };

                            module = customers;
                            break;
                        }

                    case "Business Intelligence":
                        {
                            var bi = new BusinessIntelligenceForm(_api, _session);
                            bi.NavigateToModule += OpenModuleLater;
                            module = bi;
                            break;
                        }

                    case "Sales Transactions":
                        module = new SalesForm(_api, _session);
                        break;

                    case "Reports":
                        module = new ReportsForm(_api, _session);
                        break;

                    case "Branches":
                        {
                            var branches = new BranchesForm(_api, _session);

                            // Added or (de)activated branches show up in the header picker straight away.
                            branches.BranchesChanged += () => _ = LoadBranchPickerAsync();

                            module = branches;
                            break;
                        }

                    case "Credit & Balances":
                        module = new CreditBalancesForm(_api, _session);
                        break;

                    case "Loyalty & Rewards":
                        module = new LoyaltyForm(_api, _session);
                        break;

                    case "Feedback & Inquiries":
                        module = new FeedbackForm(_api, _session);
                        break;

                    case "Terms & Conditions":
                        module = new TermsForm(_api, blockingMode: false);
                        break;

                    case "Settings":
                        module = new SettingsForm(_api, _session);
                        break;

                    case "Occasions & Reminders":
                        module = new OccasionsForm(_api, _session);
                        break;

                    case "Notifications":
                        module = new NotificationsForm(_api, _session);
                        break;

                    case "Subscription":
                        module = new MySubscriptionForm(_api);
                        break;

                    case "Users":
                        module = new UsersForm(_api, _session);
                        break;

                    case "Marketing Campaigns":
                        module = new CampaignsForm(_api);
                        break;

                    case "Audit Logs":
                        module = new AuditLogsForm(_api, _session);
                        break;

                    case "Products":
                        module = new ProductsForm(_api, _session);
                        break;

                    default:
                        module = CreatePlaceholderForm(label);
                        break;
                }

                // TopLevel must be false BEFORE the form is added to a panel.
                module.TopLevel = false;
                module.FormBorderStyle = FormBorderStyle.None;
                module.Dock = DockStyle.Fill;
                module.ShowInTaskbar = false;
                module.ControlBox = false;
                module.MaximizeBox = false;
                module.MinimizeBox = false;

                pnlContent.Controls.Add(module);

                module.Show();
                module.BringToFront();
            }
            finally
            {
                pnlContent.ResumeLayout();
            }
        }

        private Form CreatePlaceholderForm(string title)
        {
            var form = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.None,
                BackColor = FloraTheme.SoftBackground
            };

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 78,
                BackColor = Color.Transparent
            };

            header.Controls.Add(new Label
            {
                Text = title,
                Font = FloraTheme.Heading(20F),
                ForeColor = FloraTheme.PrimaryDark,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(0, 4)
            });

            header.Controls.Add(new Label
            {
                Text = $"Florafern CRM  /  {title}",
                Font = FloraTheme.Regular(9F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(2, 46)
            });

            var card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(25)
            };

            card.Controls.Add(new Label
            {
                Text =
                    $"{title}\r\n\r\n" +
                    "This module is part of the Florafern CRM workflow.\r\n" +
                    "The interface and functionality will be implemented next.",
                Font = FloraTheme.Regular(11F),
                ForeColor = FloraTheme.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(25, 25)
            });

            form.Controls.Add(card);
            form.Controls.Add(header);

            return form;
        }

        // =========================================================
        // SIGN OUT
        // =========================================================

        private async void BtnSignOut_Click(object? sender, EventArgs e)
        {
            var confirm = MessageBox.Show(
                this,
                "Sign out of Florafern CRM?",
                "Sign out",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            try
            {
                // Tell the API to forget this session token (best effort).
                await _api.HttpClient.PostAsync("api/auth/logout", null);
            }
            catch (HttpRequestException)
            {
                // API not reachable - the token disappears when the API restarts anyway.
            }

            SignedOut = true;
            Close();
        }

        /// <summary>
        /// The API no longer accepts this session. ApiCall raises this only once per session, so the
        /// message shows once even when several screens fail together. Like Sign Out, it closes the
        /// window and Program.cs shows the sign-in screen again.
        /// </summary>
        private void ApiCall_SessionEnded(object? sender, EventArgs e)
        {
            if (IsDisposed || Disposing)
                return;

            // Raised from inside an API call: finish that first, and marshal to the UI thread if needed.
            BeginInvoke(() =>
            {
                if (IsDisposed || SignedOut)
                    return;

                // Close any open dialog (Edit Customer, New Sale...) so it does not cover the message.
                // (Only top-level windows: the modules shown inside MainForm are forms too.)
                foreach (Form form in Application.OpenForms.Cast<Form>().Where(f => f != this && f.TopLevel).ToList())
                    form.Close();

                MessageBox.Show(
                    this,
                    "Your session has ended. Please sign in again.",
                    "Signed out",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                SignedOut = true;
                Close();
            });
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private static string InitialsOf(string fullName)
        {
            var parts = (fullName ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                return "?";

            string first = parts[0].Substring(0, 1);
            string last = parts.Length > 1 ? parts[^1].Substring(0, 1) : string.Empty;

            return (first + last).ToUpperInvariant();
        }

        /// <summary>"Petal &amp; Stem", or "Florafern Flowers · Lanang Branch" for staff tied to one branch.</summary>
        private string ShopLabel() =>
            _session.IsBranchRestricted && !string.IsNullOrEmpty(_session.BranchName)
                ? $"{_session.TenantName} · {_session.BranchName}"
                : _session.TenantName;

        private static (Color Fill, Color Fore) TierColors(SubscriptionTier tier) => tier switch
        {
            SubscriptionTier.Enterprise => (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14)),
            SubscriptionTier.Small => (Color.FromArgb(219, 234, 254), Color.FromArgb(29, 78, 216)),
            _ => (FloraTheme.NeutralSoft, FloraTheme.NeutralText)
        };

        private static string RoleLabel(string role) =>
            role == "SuperAdmin" ? "Super Admin" : role;

        private static (Color Fill, Color Fore) RoleColors(string role) => role switch
        {
            "Owner" => (Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217)),
            "Manager" => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 120, 60)),
            "Florist" => (Color.FromArgb(252, 231, 243), Color.FromArgb(190, 24, 93)),
            "SuperAdmin" => (Color.FromArgb(226, 232, 240), Color.FromArgb(51, 65, 85)),
            _ => (FloraTheme.NeutralSoft, FloraTheme.NeutralText)
        };
    }
}
