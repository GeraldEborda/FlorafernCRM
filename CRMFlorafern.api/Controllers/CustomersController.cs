using System.Text.RegularExpressions;
using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Loyalty;
using CRMFlorafern.domain.Validation;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    // Shop staff only. Every action below also needs a valid session token.
    [SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
    public class CustomersController : ControllerBase
    {
        private static readonly Regex PhonePattern =
            new(@"^[0-9+\-\s()]{7,30}$", RegexOptions.Compiled);

        private static readonly string[] OccasionTypes =
            { "Birthday", "Anniversary", "Other" };

        private readonly TenantDbContext _context;
        private readonly AuditLogger _audit;

        public CustomersController(TenantDbContext context, AuditLogger audit)
        {
            _context = context;
            _audit = audit;
        }

        // =========================================================
        // GET: api/customers?status=Active&tier=Gold&lastPurchase=over180&search=maria
        // List with purchase count / total spent / last purchase. Every filter is optional;
        // without filters it returns every customer (New Sale's customer picker relies on that).
        // =========================================================

        [HttpGet]
        public async Task<ActionResult<List<CustomerListItemDto>>> GetCustomers([FromQuery] CustomerFilter filter)
        {
            var customers = await Filtered(filter)
                .OrderBy(c => c.LastName)
                .ThenBy(c => c.FirstName)
                .ToListAsync();

            return Ok(customers);
        }

        // GET: api/customers/page?page=2&pageSize=25&...same filters as GET api/customers
        // focusId: return the page that contains this customer instead (e.g. one just added or renamed).
        [HttpGet("page")]
        public async Task<ActionResult<PagedResult<CustomerListItemDto>>> GetCustomersPage(
            [FromQuery] CustomerFilter filter, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] int? focusId)
        {
            var (p, size) = PagedResult<CustomerListItemDto>.Normalize(page, pageSize);
            var query = Filtered(filter);

            int total = await query.CountAsync();

            if (focusId is int id)
            {
                var target = await query
                    .Where(c => c.CustomerId == id)
                    .Select(c => new { c.LastName, c.FirstName, c.CustomerId })
                    .FirstOrDefaultAsync();

                // Its position in the list order (last name, first name, id) decides its page.
                if (target != null)
                {
                    int before = await query.CountAsync(c =>
                        string.Compare(c.LastName, target.LastName) < 0 ||
                        (c.LastName == target.LastName &&
                         (string.Compare(c.FirstName, target.FirstName) < 0 ||
                          (c.FirstName == target.FirstName && c.CustomerId < target.CustomerId))));

                    p = before / size + 1;
                }
            }

            var items = await query
                .OrderBy(c => c.LastName)
                .ThenBy(c => c.FirstName)
                .ThenBy(c => c.CustomerId)   // a stable order, so no customer appears on two pages
                .Skip((p - 1) * size)
                .Take(size)
                .ToListAsync();

            return Ok(new PagedResult<CustomerListItemDto> { Items = items, Page = p, PageSize = size, TotalCount = total });
        }

        /// <summary>
        /// Customers with their purchase totals, narrowed by the list filters. Filters on the computed
        /// totals (tier, last purchase) run in SQL as part of the same query.
        /// </summary>
        private IQueryable<CustomerListItemDto> Filtered(CustomerFilter f)
        {
            var query = _context.Customers
                .AsNoTracking()
                .Select(c => new CustomerListItemDto
                {
                    CustomerId = c.CustomerId,
                    FirstName = c.FirstName,
                    LastName = c.LastName,
                    ContactNumber = c.ContactNumber,
                    Email = c.Email,
                    Address = c.Address,
                    IsActive = c.IsActive,
                    LoyaltyPoints = c.LoyaltyPoints,
                    OutstandingBalance = c.OutstandingBalance,

                    // Voided sales count nowhere (so they do not raise the Bronze-Platinum tier either).
                    PurchaseCount = _context.SalesTransactions
                        .Count(s => s.CustomerId == c.CustomerId && s.Status != SaleStatus.Voided),

                    TotalSpent = _context.SalesTransactions
                        .Where(s => s.CustomerId == c.CustomerId && s.Status != SaleStatus.Voided)
                        .Sum(s => (decimal?)s.TotalAmount) ?? 0m,

                    LastPurchaseDate = _context.SalesTransactions
                        .Where(s => s.CustomerId == c.CustomerId && s.Status != SaleStatus.Voided)
                        .Max(s => (DateTime?)s.TransactionDate)
                });

            if (f.Status == "Active")
                query = query.Where(c => c.IsActive);
            else if (f.Status == "Inactive")
                query = query.Where(c => !c.IsActive);

            if (LoyaltyTiers.Range(f.Tier) is var (min, max))
            {
                query = query.Where(c => c.TotalSpent >= min);
                if (max is decimal upper)
                    query = query.Where(c => c.TotalSpent < upper);
            }

            DateTime now = DateTime.UtcNow;
            DateTime d30 = now.AddDays(-30), d90 = now.AddDays(-90), d180 = now.AddDays(-180);

            query = f.LastPurchase switch
            {
                LastPurchaseOptions.Within30 => query.Where(c => c.LastPurchaseDate >= d30),
                LastPurchaseOptions.Within90 => query.Where(c => c.LastPurchaseDate < d30 && c.LastPurchaseDate >= d90),
                LastPurchaseOptions.Within180 => query.Where(c => c.LastPurchaseDate < d90 && c.LastPurchaseDate >= d180),
                LastPurchaseOptions.Over180 => query.Where(c => c.LastPurchaseDate < d180),
                LastPurchaseOptions.Never => query.Where(c => c.LastPurchaseDate == null),
                _ => query
            };

            if (!string.IsNullOrWhiteSpace(f.Search))
            {
                string term = f.Search.Trim();
                query = query.Where(c =>
                    (c.FirstName + " " + c.LastName).Contains(term) ||
                    c.Email.Contains(term) ||
                    c.ContactNumber.Contains(term) ||
                    c.Address.Contains(term));
            }

            return query;
        }

        // =========================================================
        // GET: api/customers/5
        // Full profile
        // =========================================================

        [HttpGet("{id:int}")]
        public async Task<ActionResult<CustomerDetailDto>> GetCustomer(int id)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid customer ID." });

            var detail = await BuildDetailAsync(id);

            if (detail == null)
                return NotFound(new { message = "Customer not found." });

            return Ok(detail);
        }

        // =========================================================
        // POST: api/customers
        // =========================================================

        [HttpPost]
        public async Task<ActionResult<CustomerDetailDto>> CreateCustomer(
            [FromBody] CustomerSaveRequest request)
        {
            string? error = Validate(request);
            if (error != null)
                return BadRequest(new { message = error });

            // One active record per phone number: offer the existing customer instead of a duplicate.
            if (await FindActiveByContactAsync(request.ContactNumber) is Customer existing)
            {
                string existingName = NameOf(existing);

                return Conflict(new DuplicateCustomerDto
                {
                    Message = $"{existingName} already has this number.",
                    CustomerId = existing.CustomerId,
                    CustomerName = existingName
                });
            }

            var customer = new Customer
            {
                CustomerId = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                LoyaltyPoints = 0,
                OutstandingBalance = 0m
            };

            ApplyProfile(customer, request);
            ApplyPreference(customer, request);
            SyncOccasions(customer, request);

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            await _audit.LogAsync(AuditActions.CustomerCreated, $"Added {NameOf(customer)}.", "Customer", customer.CustomerId);

            var detail = await BuildDetailAsync(customer.CustomerId);

            return CreatedAtAction(
                nameof(GetCustomer),
                new { id = customer.CustomerId },
                detail);
        }

        // =========================================================
        // PUT: api/customers/5
        // Update profile + preferences + occasions
        // (points, balance, created date and active flag are NOT
        //  taken from the client)
        // =========================================================

        [HttpPut("{id:int}")]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]   // Florists cannot edit
        public async Task<ActionResult<CustomerDetailDto>> UpdateCustomer(
            int id,
            [FromBody] CustomerSaveRequest request)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid customer ID." });

            string? error = Validate(request);
            if (error != null)
                return BadRequest(new { message = error });

            var customer = await _context.Customers
                .Include(c => c.Preference)
                .Include(c => c.Occasions)
                .FirstOrDefaultAsync(c => c.CustomerId == id);

            if (customer == null)
                return NotFound(new { message = "Customer not found." });

            var before = (customer.FirstName, customer.LastName, customer.ContactNumber, customer.Email, customer.Address);

            ApplyProfile(customer, request);
            ApplyPreference(customer, request);
            SyncOccasions(customer, request);

            await _context.SaveChangesAsync();

            await _audit.LogAsync(AuditActions.CustomerUpdated,
                $"Edited {NameOf(customer)}: {ChangedFields(before, customer)}.", "Customer", customer.CustomerId);

            return Ok(await BuildDetailAsync(id));
        }

        // =========================================================
        // PUT: api/customers/5/status
        // Activate / deactivate. Customers are never deleted; this is
        // the only way to take one out of active use.
        // =========================================================

        [HttpPut("{id:int}/status")]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]   // Florists cannot (de)activate
        public async Task<IActionResult> SetStatus(
            int id,
            [FromBody] SetCustomerStatusRequest request)
        {
            if (id <= 0)
                return BadRequest(new { message = "Invalid customer ID." });

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == id);

            if (customer == null)
                return NotFound(new { message = "Customer not found." });

            // Money that is still owed must be collected first (Credit & Balances), not hidden.
            if (!request.IsActive && customer.IsActive && customer.OutstandingBalance > 0m)
                return BadRequest(new { message = $"Settle or collect {NameOf(customer)}'s ₱{customer.OutstandingBalance:N2} balance before deactivating." });

            customer.IsActive = request.IsActive;
            await _context.SaveChangesAsync();

            await _audit.LogAsync(AuditActions.CustomerStatusChanged,
                $"{(request.IsActive ? "Activated" : "Deactivated")} {NameOf(customer)}.", "Customer", customer.CustomerId);

            return NoContent();
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private static string NameOf(Customer c) => $"{c.FirstName} {c.LastName}".Trim();

        /// <summary>
        /// The shop's active customer with the same contact number, compared by digits only so
        /// "0917 123 4567", "0917-123-4567" and "+63 917 123 4567" all match.
        /// </summary>
        private async Task<Customer?> FindActiveByContactAsync(string? contactNumber)
        {
            string wanted = ContactDigits(contactNumber);

            // Numbers are stored as typed, so they are compared here rather than in SQL.
            var candidates = await _context.Customers
                .AsNoTracking()
                .Where(c => c.IsActive)
                .Select(c => new Customer
                {
                    CustomerId = c.CustomerId,
                    FirstName = c.FirstName,
                    LastName = c.LastName,
                    ContactNumber = c.ContactNumber
                })
                .ToListAsync();

            return candidates
                .OrderBy(c => c.CustomerId)
                .FirstOrDefault(c => ContactDigits(c.ContactNumber) == wanted);
        }

        /// <summary>Digits only; a Philippine +63 prefix becomes the local 0 (639171234567 → 09171234567).</summary>
        private static string ContactDigits(string? value)
        {
            string digits = new((value ?? string.Empty).Where(char.IsDigit).ToArray());

            return digits.Length == 12 && digits.StartsWith("63")
                ? "0" + digits[2..]
                : digits;
        }

        /// <summary>For the audit log: which profile fields an edit changed.</summary>
        private static string ChangedFields(
            (string First, string Last, string Contact, string Email, string Address) before, Customer after)
        {
            var changed = new List<string>();

            if (before.First != after.FirstName || before.Last != after.LastName) changed.Add("name");
            if (before.Contact != after.ContactNumber) changed.Add("contact number");
            if (before.Email != after.Email) changed.Add("email");
            if (before.Address != after.Address) changed.Add("address");

            return changed.Count > 0
                ? string.Join(", ", changed) + " (and preferences/occasions as saved)"
                : "preferences or occasions";
        }

        private async Task<CustomerDetailDto?> BuildDetailAsync(int id)
        {
            var customer = await _context.Customers
                .AsNoTracking()
                .Include(c => c.Preference)
                .Include(c => c.Occasions)
                .FirstOrDefaultAsync(c => c.CustomerId == id);

            if (customer == null)
                return null;

            var sales = _context.SalesTransactions
                .NotVoided()
                .AsNoTracking()
                .Where(s => s.CustomerId == id);

            int purchaseCount = await sales.CountAsync();

            decimal totalSpent = await sales
                .SumAsync(s => (decimal?)s.TotalAmount) ?? 0m;

            DateTime? lastPurchase = await sales
                .MaxAsync(s => (DateTime?)s.TransactionDate);

            var history = await sales
                .Include(s => s.SalesDetails)
                    .ThenInclude(d => d.Product)
                .OrderByDescending(s => s.TransactionDate)
                .ThenByDescending(s => s.SalesTransactionId)
                .Take(50)
                .ToListAsync();

            var pref = customer.Preference;

            return new CustomerDetailDto
            {
                CustomerId = customer.CustomerId,
                FirstName = customer.FirstName,
                LastName = customer.LastName,
                ContactNumber = customer.ContactNumber,
                Email = customer.Email,
                Address = customer.Address,
                IsActive = customer.IsActive,
                CreatedAt = customer.CreatedAt,
                LoyaltyPoints = customer.LoyaltyPoints,
                OutstandingBalance = customer.OutstandingBalance,

                PurchaseCount = purchaseCount,
                TotalSpent = totalSpent,
                LastPurchaseDate = lastPurchase,

                PreferredFlowerTypes = pref?.PreferredFlowerTypes ?? string.Empty,
                PreferredColors = pref?.PreferredColors ?? string.Empty,
                ArrangementPreferences = pref?.ArrangementPreferences ?? string.Empty,
                Notes = pref?.Notes ?? string.Empty,
                MarketingConsent = pref?.MarketingConsent ?? false,
                PrivacyConsent = pref?.PrivacyConsent ?? false,
                ConsentDate = pref?.ConsentDate,

                Occasions = customer.Occasions
                    .OrderBy(o => o.OccasionType)
                    .ThenBy(o => o.OccasionDate)
                    .Select(o => new OccasionDto
                    {
                        OccasionId = o.CustomerOccasionId,
                        OccasionType = o.OccasionType,
                        PersonAssociated = o.PersonAssociated,
                        OccasionDate = o.OccasionDate,
                        ReminderEnabled = o.ReminderEnabled
                    })
                    .ToList(),

                Purchases = history
                    .Select(s => new PurchaseHistoryItemDto
                    {
                        SalesTransactionId = s.SalesTransactionId,
                        TransactionDate = s.TransactionDate,
                        TotalAmount = s.TotalAmount,
                        AmountPaid = s.AmountPaid,
                        RemainingBalance = s.RemainingBalance,
                        PaymentStatus = s.PaymentStatus,
                        PaymentMethod = s.PaymentMethod,
                        Items = string.Join(", ", s.SalesDetails.Select(d =>
                            $"{d.Quantity}\u00D7 {d.Product?.ProductName ?? "Item"}"))
                    })
                    .ToList()
            };
        }

        private static string Clean(string? value) => (value ?? string.Empty).Trim();

        private static string? CleanOrNull(string? value)
        {
            string v = Clean(value);
            return v.Length == 0 ? null : v;
        }

        private static string NormalizeType(string? type)
        {
            string t = Clean(type);
            return OccasionTypes.FirstOrDefault(
                       x => x.Equals(t, StringComparison.OrdinalIgnoreCase))
                   ?? "Other";
        }

        private static void ApplyProfile(Customer customer, CustomerSaveRequest r)
        {
            customer.FirstName = Clean(r.FirstName);
            customer.LastName = Clean(r.LastName);
            customer.ContactNumber = Clean(r.ContactNumber);
            customer.Email = Clean(r.Email);
            customer.Address = Clean(r.Address);
        }

        private static void ApplyPreference(Customer customer, CustomerSaveRequest r)
        {
            var pref = customer.Preference;

            if (pref == null)
            {
                pref = new CustomerPreference();
                customer.Preference = pref;
            }

            bool hadConsent = pref.PrivacyConsent;

            pref.PreferredFlowerTypes = Clean(r.PreferredFlowerTypes);
            pref.PreferredColors = Clean(r.PreferredColors);
            pref.ArrangementPreferences = Clean(r.ArrangementPreferences);
            pref.Notes = Clean(r.Notes);
            pref.MarketingConsent = r.MarketingConsent;
            pref.PrivacyConsent = r.PrivacyConsent;

            // Only stamp the date when consent is first given
            // (the old form reset it on every save).
            if (r.PrivacyConsent && (!hadConsent || pref.ConsentDate == null))
                pref.ConsentDate = DateTime.UtcNow;
        }

        private void SyncOccasions(Customer customer, CustomerSaveRequest r)
        {
            var incoming = r.Occasions ?? new List<OccasionDto>();

            var keepIds = incoming
                .Where(o => o.OccasionId > 0)
                .Select(o => o.OccasionId)
                .ToHashSet();

            // Remove occasions the client no longer sends
            var toRemove = customer.Occasions
                .Where(o => !keepIds.Contains(o.CustomerOccasionId))
                .ToList();

            if (toRemove.Count > 0)
                _context.CustomerOccasions.RemoveRange(toRemove);

            // Update existing / add new
            foreach (var dto in incoming)
            {
                var existing = dto.OccasionId > 0
                    ? customer.Occasions.FirstOrDefault(
                        o => o.CustomerOccasionId == dto.OccasionId)
                    : null;

                if (existing == null)
                {
                    customer.Occasions.Add(new CustomerOccasion
                    {
                        OccasionType = NormalizeType(dto.OccasionType),
                        PersonAssociated = CleanOrNull(dto.PersonAssociated),
                        OccasionDate = dto.OccasionDate.Date,
                        ReminderEnabled = dto.ReminderEnabled
                    });
                }
                else
                {
                    existing.OccasionType = NormalizeType(dto.OccasionType);
                    existing.PersonAssociated = CleanOrNull(dto.PersonAssociated);
                    existing.OccasionDate = dto.OccasionDate.Date;
                    existing.ReminderEnabled = dto.ReminderEnabled;
                }
            }
        }

        private static string? Validate(CustomerSaveRequest? r)
        {
            if (r == null)
                return "Customer information is required.";

            string first = Clean(r.FirstName);
            string last = Clean(r.LastName);
            string contact = Clean(r.ContactNumber);
            string email = Clean(r.Email);

            if (first.Length == 0) return "First name is required.";
            if (first.Length > 100) return "First name must be 100 characters or fewer.";

            if (last.Length == 0) return "Last name is required.";
            if (last.Length > 100) return "Last name must be 100 characters or fewer.";

            if (contact.Length == 0) return "Contact number is required.";
            if (!PhonePattern.IsMatch(contact) || contact.Count(char.IsDigit) < 7)
                return "Please enter a valid contact number.";

            // Same email rule as staff accounts (DetailRules); the Customers column holds 150 characters.
            if (DetailRules.Email(email, maxLength: 150) is string emailError)
                return emailError;

            if (Clean(r.Address).Length > 300) return "Address must be 300 characters or fewer.";
            if (Clean(r.PreferredFlowerTypes).Length > 500) return "Preferred flower types are too long.";
            if (Clean(r.PreferredColors).Length > 300) return "Preferred colors are too long.";
            if (Clean(r.ArrangementPreferences).Length > 500) return "Preferred arrangements are too long.";
            if (Clean(r.Notes).Length > 1000) return "Notes must be 1000 characters or fewer.";

            if (!r.PrivacyConsent)
                return "Data / privacy consent is required before saving customer information.";

            foreach (var o in r.Occasions ?? new List<OccasionDto>())
            {
                if (o.OccasionDate.Year < 1900 || o.OccasionDate.Year > 2100)
                    return "One of the occasion dates is not valid.";

                if (Clean(o.PersonAssociated).Length > 150)
                    return "Occasion person names must be 150 characters or fewer.";

                if (NormalizeType(o.OccasionType) == "Other" && Clean(o.PersonAssociated).Length == 0)
                    return "Please enter the person for an \"Other\" occasion.";
            }

            return null;
        }
    }
}
