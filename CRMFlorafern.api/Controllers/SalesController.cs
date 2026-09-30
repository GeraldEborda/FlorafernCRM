using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.api.Time;
using PaymentMethodNames = CRMFlorafern.api.Sales.PaymentMethods;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.Security;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers
{
    /// <summary>
    /// Sales transactions.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
    public class SalesController : ControllerBase
    {
        private readonly TenantDbContext _context;
        private readonly MasterDbContext _master;   // accounts, for discount approvals
        private readonly ITenantContext _tenant;
        private readonly AuditLogger _audit;

        public SalesController(TenantDbContext context, MasterDbContext master, ITenantContext tenant, AuditLogger audit)
        {
            _context = context;
            _master = master;
            _tenant = tenant;
            _audit = audit;
        }

        // =========================================================
        // GET: api/sales?from=2026-09-01&to=2026-09-30&status=Partial&branchId=2&search=maria
        // (newest first; every filter optional; staff assigned to a branch only see that branch)
        // =========================================================

        [HttpGet]
        public async Task<ActionResult<List<SaleListItemDto>>> GetSales([FromQuery] SalesFilter filter)
        {
            var sales = await Filtered(filter)
                .AsNoTracking()
                .Include(s => s.Branch)
                .Include(s => s.SalesDetails)
                    .ThenInclude(d => d.Product)
                .OrderByDescending(s => s.TransactionDate)
                .ThenByDescending(s => s.SalesTransactionId)
                .Take(2000)
                .ToListAsync();

            var names = await LoadCustomerNamesAsync(sales.Select(s => s.CustomerId));

            return Ok(sales.Select(s => ToListItem(s, names)).ToList());
        }

        // =========================================================
        // GET: api/sales/page?page=2&pageSize=25&...same filters as GET api/sales
        // One page of the list, plus totals over all matching sales.
        // =========================================================

        [HttpGet("page")]
        public async Task<ActionResult<SalesPageDto>> GetSalesPage(
            [FromQuery] SalesFilter filter, [FromQuery] int? page, [FromQuery] int? pageSize)
        {
            var (p, size) = PagedResult<SaleListItemDto>.Normalize(page, pageSize);
            var query = Filtered(filter);

            // Voided sales are listed (so the count includes them) but add nothing to the totals.
            var totals = await query
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Count = g.Count(),
                    Amount = g.Sum(s => s.Status == SaleStatus.Voided ? 0m : s.TotalAmount),
                    Paid = g.Sum(s => s.Status == SaleStatus.Voided ? 0m : s.AmountPaid),
                    Outstanding = g.Sum(s => s.Status == SaleStatus.Voided ? 0m : s.RemainingBalance)
                })
                .FirstOrDefaultAsync();

            var sales = await query
                .AsNoTracking()
                .Include(s => s.Branch)
                .Include(s => s.SalesDetails)
                    .ThenInclude(d => d.Product)
                .OrderByDescending(s => s.TransactionDate)
                .ThenByDescending(s => s.SalesTransactionId)
                .Skip((p - 1) * size)
                .Take(size)
                .ToListAsync();

            var names = await LoadCustomerNamesAsync(sales.Select(s => s.CustomerId));

            return Ok(new SalesPageDto
            {
                Items = sales.Select(s => ToListItem(s, names)).ToList(),
                Page = p,
                PageSize = size,
                TotalCount = totals?.Count ?? 0,
                TotalAmount = totals?.Amount ?? 0m,
                TotalPaid = totals?.Paid ?? 0m,
                TotalOutstanding = totals?.Outstanding ?? 0m
            });
        }

        // =========================================================
        // GET: api/sales/5
        // =========================================================

        [HttpGet("{id:int}")]
        public async Task<ActionResult<SaleListItemDto>> GetSale(int id)
        {
            var sale = await _context.SalesTransactions
                .InBranch(BranchScope.Resolve(_tenant, null))
                .AsNoTracking()
                .Include(s => s.Branch)
                .Include(s => s.SalesDetails)
                    .ThenInclude(d => d.Product)
                .FirstOrDefaultAsync(s => s.SalesTransactionId == id);

            if (sale == null)
                return NotFound(new { message = "Sale not found." });

            var names = await LoadCustomerNamesAsync(new[] { sale.CustomerId });

            return Ok(ToListItem(sale, names));
        }

        // =========================================================
        // POST: api/sales
        // =========================================================

        [HttpPost]
        public Task<ActionResult<SaleReceiptDto>> CreateSale([FromBody] CreateSaleRequest request) =>
            Concurrency.RetryOnceAsync(_context, () => CreateSaleCoreAsync(request));

        private async Task<ActionResult<SaleReceiptDto>> CreateSaleCoreAsync(CreateSaleRequest request)
        {
            if (request == null)
                return Bad("Sale information is required.");

            if (request.CustomerId <= 0)
                return Bad("Please select a customer.");

            if (request.Items == null || request.Items.Count == 0)
                return Bad("Add at least one product.");

            if (request.Items.Any(i => i.Quantity <= 0 || i.Quantity > 999))
                return Bad("Quantity must be between 1 and 999.");

            string? method = PaymentMethodNames.Normalize(request.PaymentMethod);
            if (method == null)
                return Bad("Choose a payment method: Cash, GCash, PayMaya or Card.");

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == request.CustomerId);

            if (customer == null)
                return Bad("Customer not found.");

            if (!customer.IsActive)
                return Bad("This customer is inactive. Reactivate them before recording a sale.");

            // ---- branch: staff assigned to a branch always sell at their own branch ----

            int? branchId = _tenant.IsBranchRestricted
                ? _tenant.BranchId
                : request.BranchId ?? _tenant.BranchId;

            var branch = await _context.Branches.FirstOrDefaultAsync(b => b.BranchId == branchId);

            if (branch == null)
                return Bad("Branch not found.");

            if (!branch.IsActive)
                return Bad($"{branch.Name} is inactive. Choose another branch.");

            // Merge duplicate product lines
            var wanted = request.Items
                .GroupBy(i => i.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToList();

            var ids = wanted.Select(w => w.ProductId).ToList();

            var products = await _context.Products
                .Where(p => ids.Contains(p.ProductId))
                .ToListAsync();

            if (products.Count != ids.Count)
                return Bad("One or more products were not found.");

            if (products.Any(p => !p.IsActive))
                return Bad("One or more products are no longer available.");

            var details = new List<SalesDetail>();
            var lines = new List<ReceiptLineDto>();
            decimal subtotal = 0m;

            foreach (var w in wanted)
            {
                var product = products.First(p => p.ProductId == w.ProductId);
                decimal lineTotal = product.UnitPrice * w.Quantity;

                subtotal += lineTotal;

                details.Add(new SalesDetail
                {
                    ProductId = product.ProductId,
                    Quantity = w.Quantity,
                    UnitPrice = product.UnitPrice,
                    Discount = 0m,
                    Subtotal = lineTotal
                });

                lines.Add(new ReceiptLineDto
                {
                    Name = product.ProductName,
                    Quantity = w.Quantity,
                    UnitPrice = product.UnitPrice,
                    Subtotal = lineTotal
                });
            }

            // ---- loyalty redemption (1 point = ₱1, multiples of 100) ----

            int redeem = request.PointsToRedeem;

            if (redeem < 0 || redeem % 100 != 0)
                return Bad("Points can only be redeemed in multiples of 100.");

            if (redeem > customer.LoyaltyPoints)
                return Bad("The customer does not have enough loyalty points.");

            decimal pointsDiscount = redeem;

            if (pointsDiscount > subtotal)
                return Bad("The points discount cannot be more than the order subtotal.");

            decimal afterPoints = subtotal - pointsDiscount;

            // ---- manual discount (Manager/Owner approval) ----

            decimal manualDiscount = 0m;
            string? discountCode = null, discountReason = null, discountText = null;
            User? approver = null;

            if (request.DiscountValue != 0m)
            {
                bool percent = string.Equals(request.DiscountType, "Percent", StringComparison.OrdinalIgnoreCase);

                if (!percent && !string.Equals(request.DiscountType, "Amount", StringComparison.OrdinalIgnoreCase))
                    return Bad("Choose a discount type: Percent or Amount.");

                if (request.DiscountValue < 0m)
                    return Bad("The discount cannot be negative.");

                if (percent && request.DiscountValue > 100m)
                    return Bad("A percentage discount cannot be more than 100%.");

                manualDiscount = percent
                    ? Math.Round(afterPoints * request.DiscountValue / 100m, 2, MidpointRounding.AwayFromZero)
                    : Math.Round(request.DiscountValue, 2, MidpointRounding.AwayFromZero);

                if (manualDiscount > afterPoints)
                    return Bad($"The discount cannot be more than the order total ({afterPoints:N2}).");

                discountReason = (request.DiscountReason ?? string.Empty).Trim();
                if (discountReason.Length == 0)
                    return Bad("Please give a reason for the discount.");
                if (discountReason.Length > 200)
                    return Bad("The discount reason must be 200 characters or fewer.");

                discountCode = string.IsNullOrWhiteSpace(request.DiscountCode) ? null : request.DiscountCode.Trim().ToUpperInvariant();
                if (discountCode?.Length > 30)
                    return Bad("The discount code must be 30 characters or fewer.");

                discountText = percent
                    ? $"{request.DiscountValue:0.##}% = ₱{manualDiscount:N2}"
                    : $"₱{manualDiscount:N2}";

                var (who, approvalError) = await ResolveDiscountApproverAsync(request, branch.BranchId);

                if (approvalError != null)
                {
                    await _audit.LogAsync(AuditActions.DiscountApprovalFailed,
                        $"{discountText} discount for {customer.FirstName} {customer.LastName} was not approved: {approvalError}",
                        "Customer", customer.CustomerId);

                    return StatusCode(StatusCodes.Status403Forbidden, new { message = approvalError });
                }

                approver = who;
            }

            decimal total = afterPoints - manualDiscount;

            // ---- payment ----

            decimal paid = request.AmountPaid;

            if (paid < 0m)
                return Bad("Amount paid cannot be negative.");

            if (paid > total)
                return Bad("Amount paid cannot be more than the total.");

            decimal remaining = total - paid;

            string status = remaining == 0m
                ? "Fully Paid"
                : paid > 0m
                    ? "Partial"
                    : "Credit";

            int earned = (int)Math.Floor(total / 100m);

            var transaction = new SalesTransaction
            {
                CustomerId = customer.CustomerId,
                BranchId = branch.BranchId,
                TransactionDate = DateTime.UtcNow,
                Subtotal = subtotal,
                Discount = pointsDiscount,
                TotalAmount = total,
                AmountPaid = paid,
                RemainingBalance = remaining,
                PaymentStatus = status,
                PaymentMethod = method,
                ManualDiscount = manualDiscount,
                DiscountCode = discountCode,
                DiscountReason = discountReason,
                DiscountApprovedByUserId = approver?.UserId,
                SalesDetails = details
            };

            _context.SalesTransactions.Add(transaction);

            customer.OutstandingBalance += remaining;
            customer.LoyaltyPoints += earned - redeem;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)   // that one: Concurrency retries
            {
                return StatusCode(500, new
                {
                    message = "The sale could not be saved. Please try again."
                });
            }

            await _audit.LogAsync(AuditActions.SaleCreated,
                $"TXN-{transaction.SalesTransactionId:D6}: ₱{total:N2} to {customer.FirstName} {customer.LastName} " +
                $"at {branch.Name} ({status}, {method}).",
                "Sale", transaction.SalesTransactionId);

            if (approver != null)
            {
                await _audit.LogAsync(AuditActions.DiscountApproved,
                    $"TXN-{transaction.SalesTransactionId:D6}: {discountText} off ₱{afterPoints:N2}" +
                    $"{(discountCode != null ? $" (code {discountCode})" : "")}, approved by {approver.FullName} " +
                    $"({approver.Username}, {approver.Role}). Reason: {discountReason}",
                    "Sale", transaction.SalesTransactionId);
            }

            var receipt = new SaleReceiptDto
            {
                SalesTransactionId = transaction.SalesTransactionId,
                TransactionDate = transaction.TransactionDate,
                CustomerName = $"{customer.FirstName} {customer.LastName}".Trim(),
                PaymentMethod = method,
                PaymentStatus = status,
                BranchName = branch.Name,
                Subtotal = subtotal,
                PointsDiscount = pointsDiscount,
                ManualDiscount = manualDiscount,
                DiscountCode = discountCode,
                DiscountApprovedBy = approver?.FullName,
                TotalAmount = total,
                AmountPaid = paid,
                RemainingBalance = remaining,
                PointsEarned = earned,
                PointsRedeemed = redeem,
                NewPointsBalance = customer.LoyaltyPoints,
                Lines = lines
            };

            return CreatedAtAction(
                nameof(GetSale),
                new { id = transaction.SalesTransactionId },
                receipt);
        }

        // =========================================================
        // POST: api/sales/5/void   { "reason": "Rang up the wrong customer" }
        // A mistaken sale is voided, never deleted: it stays in the list (greyed out) but no longer
        // counts in revenue, points, balances or lifetime spend (NotVoided() everywhere).
        // =========================================================

        [HttpPost("{id:int}/void")]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]
        public Task<ActionResult<SaleListItemDto>> VoidSale(int id, [FromBody] VoidSaleRequest? request) =>
            Concurrency.RetryOnceAsync(_context, () => VoidSaleCoreAsync(id, request));

        private async Task<ActionResult<SaleListItemDto>> VoidSaleCoreAsync(int id, VoidSaleRequest? request)
        {
            string reason = (request?.Reason ?? string.Empty).Trim();

            if (reason.Length == 0)
                return Bad("Please give a reason for voiding the sale.");

            if (reason.Length > 200)
                return Bad("The reason must be 200 characters or fewer.");

            var sale = await _context.SalesTransactions
                .Include(s => s.Branch)
                .Include(s => s.SalesDetails)
                    .ThenInclude(d => d.Product)
                .FirstOrDefaultAsync(s => s.SalesTransactionId == id);

            if (sale == null)
                return NotFound(new { message = "Sale not found." });

            // A Manager tied to one branch voids only that branch's sales (same rule as approving discounts).
            if (_tenant.IsBranchRestricted && sale.BranchId != _tenant.BranchId)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only void sales made at your own branch." });

            string reference = $"TXN-{sale.SalesTransactionId:D6}";

            if (sale.IsVoided)
                return Conflict(new { message = $"{reference} was already voided on {sale.VoidedAt?.ToLocalTime():MMM d, yyyy}." });

            var customer = await _context.Customers.FirstOrDefaultAsync(c => c.CustomerId == sale.CustomerId);

            if (customer == null)
                return NotFound(new { message = "The sale's customer was not found." });

            // ---- points: take back what the sale earned, give back what it redeemed ----

            int earned = (int)Math.Floor(sale.TotalAmount / 100m);
            int redeemed = (int)sale.Discount;
            int pointsBefore = customer.LoyaltyPoints;
            int pointsTarget = pointsBefore - earned + redeemed;
            int pointsShort = pointsTarget < 0 ? -pointsTarget : 0;   // already spent (e.g. on a reward)

            customer.LoyaltyPoints = Math.Max(0, pointsTarget);

            // ---- balance: remove what is still unpaid on this sale. Money already paid (at the counter or
            //      later through Credit & Balances) is not refunded; those CreditPayment rows stay. ----

            decimal unpaid = sale.RemainingBalance;
            decimal paid = sale.AmountPaid;
            decimal balanceBefore = customer.OutstandingBalance;

            customer.OutstandingBalance = Math.Max(0m, balanceBefore - unpaid);

            // Lifetime spend (and so the Bronze-Platinum tier) is not stored: it is the sum of the sales
            // that count, so marking the sale Voided lowers it.
            sale.Status = SaleStatus.Voided;
            sale.VoidedAt = DateTime.UtcNow;
            sale.VoidedByUserId = HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int userId
                ? userId
                : null;
            sale.VoidReason = reason;

            await _context.SaveChangesAsync();

            string name = $"{customer.FirstName} {customer.LastName}".Trim();

            string points = $"points -{earned:N0} earned" +
                            (redeemed > 0 ? $", +{redeemed:N0} redeemed given back" : "") +
                            $" ({pointsBefore:N0} → {customer.LoyaltyPoints:N0}" +
                            (pointsShort > 0 ? $"; {pointsShort:N0} already spent, so set to 0" : "") + ")";

            string balance = unpaid > 0m
                ? $"unpaid ₱{unpaid:N2} removed from balance (₱{balanceBefore:N2} → ₱{customer.OutstandingBalance:N2})"
                : "nothing unpaid";

            string refund = paid > 0m
                ? $" ₱{paid:N2} already paid on it (at the counter and/or via Credit & Balances) was not refunded."
                : string.Empty;

            await _audit.LogAsync(AuditActions.SaleVoided,
                $"{reference} voided: ₱{sale.TotalAmount:N2} to {name}. Reason: {reason}. Reversed {points}; {balance}.{refund}",
                "Sale", sale.SalesTransactionId);

            var names = new Dictionary<int, string> { [customer.CustomerId] = name };
            return Ok(ToListItem(sale, names));
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private BadRequestObjectResult Bad(string message) =>
            BadRequest(new { message });

        /// <summary>
        /// Who approves a manual discount. A Manager or Owner ringing up the sale approves it themselves.
        /// A Florist needs a Manager or Owner of the same shop to type their username and password;
        /// a Manager tied to one branch can only approve sales at that branch. Wrong credentials get one
        /// generic message, so the dialog does not reveal which usernames exist.
        /// </summary>
        private async Task<(User? Approver, string? Error)> ResolveDiscountApproverAsync(CreateSaleRequest request, int saleBranchId)
        {
            int userId = HttpContext.Items.TryGetValue(SessionAuthAttribute.UserIdKey, out var uid) && uid is int id ? id : 0;
            var current = await _master.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);

            if (current is { Role: UserRole.Owner or UserRole.Manager })
                return (current, null);

            string username = (request.ApproverUsername ?? string.Empty).Trim();

            if (username.Length == 0 || string.IsNullOrEmpty(request.ApproverPassword))
                return (null, "A Manager or Owner must approve this discount.");

            const string invalid = "Approval failed: wrong username or password, or that account cannot approve discounts.";

            // Same lockout as sign-in (shared counter): refused even with the right password.
            if (LoginThrottle.IsLocked(username, out var wait))
                return (null, LoginThrottle.LockedMessage(wait));

            // The master database holds every shop's accounts, so limit to this shop explicitly.
            var approver = await _master.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Username == username && u.TenantId == _tenant.TenantId);

            bool passwordOk = approver != null &&
                              PasswordHasher.Verify(request.ApproverPassword!, approver.PasswordHash, approver.PasswordSalt);

            if (approver != null && !passwordOk)
            {
                // Only this shop's accounts are counted, so the dialog cannot lock out another shop's user.
                if (LoginThrottle.RecordFailure(username))
                {
                    await _audit.LogAsync(AuditActions.AccountLocked,
                        $"{approver.FullName} ({approver.Username}) was locked for {LoginThrottle.LockDuration.TotalMinutes:0} minutes " +
                        $"after {LoginThrottle.MaxFailures} failed discount approvals.",
                        "User", approver.UserId);
                }
            }
            else if (passwordOk)
            {
                LoginThrottle.Reset(username);
            }

            if (approver == null || !passwordOk || !approver.IsActive || approver.Role is not (UserRole.Owner or UserRole.Manager))
                return (null, invalid);

            if (approver.UserId == userId)
                return (null, "You cannot approve your own discount.");

            // A branch-tied Manager approves only at their own branch (only while the plan has branches).
            bool branchTied = approver.BranchId != null &&
                              _tenant.Tier is SubscriptionTier t && TierFeatures.Has(t, Feature.Branching);

            if (branchTied && approver.BranchId != saleBranchId)
                return (null, $"{approver.FullName} can only approve discounts at their own branch.");

            return (approver, null);
        }

        /// <summary>The shop's sales narrowed by the list filters (and always by the user's branch scope).</summary>
        private IQueryable<SalesTransaction> Filtered(SalesFilter f)
        {
            var query = _context.SalesTransactions.InBranch(BranchScope.Resolve(_tenant, f.BranchId));

            // Dates are stored in UTC; the filter is in the shop's local (Manila) days.
            if (f.From is DateTime from)
            {
                DateTime fromUtc = ShopClock.ToUtc(from.Date);
                query = query.Where(s => s.TransactionDate >= fromUtc);
            }

            if (f.To is DateTime to)
            {
                DateTime toUtc = ShopClock.ToUtc(to.Date.AddDays(1));
                query = query.Where(s => s.TransactionDate < toUtc);
            }

            // "Voided" lists voided sales; a payment status lists the sales that count with that status.
            if (f.Status == SaleStatus.Voided)
                query = query.Where(s => s.Status == SaleStatus.Voided);
            else if (!string.IsNullOrWhiteSpace(f.Status))
                query = query.Where(s => s.PaymentStatus == f.Status && s.Status != SaleStatus.Voided);

            if (!string.IsNullOrWhiteSpace(f.Search))
            {
                string term = f.Search.Trim();

                // "TXN-000123", "000123" or "123" finds that transaction; anything else searches customer names.
                string digits = term.StartsWith("TXN-", StringComparison.OrdinalIgnoreCase) ? term[4..] : term;

                query = int.TryParse(digits, out int id)
                    ? query.Where(s => s.SalesTransactionId == id ||
                                       (s.Customer!.FirstName + " " + s.Customer.LastName).Contains(term))
                    : query.Where(s => (s.Customer!.FirstName + " " + s.Customer.LastName).Contains(term));
            }

            return query;
        }

        private async Task<Dictionary<int, string>> LoadCustomerNamesAsync(IEnumerable<int> customerIds)
        {
            var ids = customerIds.Distinct().ToList();

            var rows = await _context.Customers
                .AsNoTracking()
                .Where(c => ids.Contains(c.CustomerId))
                .Select(c => new { c.CustomerId, c.FirstName, c.LastName })
                .ToListAsync();

            return rows.ToDictionary(
                r => r.CustomerId,
                r => $"{r.FirstName} {r.LastName}".Trim());
        }

        private static SaleListItemDto ToListItem(SalesTransaction s, Dictionary<int, string> names)
        {
            return new SaleListItemDto
            {
                SalesTransactionId = s.SalesTransactionId,
                TransactionDate = s.TransactionDate,
                CustomerId = s.CustomerId,
                CustomerName = names.TryGetValue(s.CustomerId, out var name) ? name : "Customer",
                Items = string.Join(", ", s.SalesDetails.Select(d =>
                    $"{d.Quantity}\u00D7 {d.Product?.ProductName ?? "Item"}")),
                Subtotal = s.Subtotal,
                Discount = s.Discount,
                TotalAmount = s.TotalAmount,
                AmountPaid = s.AmountPaid,
                RemainingBalance = s.RemainingBalance,
                PaymentStatus = s.PaymentStatus,
                PaymentMethod = s.PaymentMethod,
                ManualDiscount = s.ManualDiscount,
                DiscountCode = s.DiscountCode,
                DiscountReason = s.DiscountReason,
                BranchId = s.BranchId,
                BranchName = s.Branch?.Name ?? string.Empty,
                Status = s.Status,
                VoidedAt = s.VoidedAt,
                VoidReason = s.VoidReason
            };
        }
    }
}
