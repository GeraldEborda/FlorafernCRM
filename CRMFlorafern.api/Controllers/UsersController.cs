using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Security;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Staff accounts of the signed-in shop. Owner and Manager can list them. The Owner can create
/// Manager/Florist accounts, edit them, set their branch, (de)activate them and reset passwords.
/// A Manager can do the same for Florists only (never another Manager or the Owner), and a Manager
/// assigned to one branch only for Florists at that branch.
/// Each shop has one Owner, created by the Super Admin; nobody can create or demote an Owner here.
/// </summary>
[ApiController]
[Route("api/users")]
[SessionAuth(UserRole.Owner, UserRole.Manager)]
public class UsersController : ControllerBase
{
    private static readonly UserRole[] StaffRoles = { UserRole.Manager, UserRole.Florist };

    private readonly CrmDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly AuditLogger _audit;

    public UsersController(CrmDbContext db, ITenantContext tenant, AuditLogger audit)
    {
        _db = db;
        _tenant = tenant;
        _audit = audit;
    }

    private int TenantId => _tenant.TenantId!.Value;

    private bool ShopHasBranches => _tenant.Tier is SubscriptionTier t && TierFeatures.Has(t, Feature.Branching);

    /// <summary>Users are not tenant-filtered (sign-in needs them), so always limit to this shop.</summary>
    private IQueryable<User> ShopUsers() => _db.Users.Where(u => u.TenantId == TenantId);

    // =============================================================
    // GET: api/users
    // =============================================================

    [HttpGet]
    public async Task<ActionResult<List<StaffUserDto>>> GetStaff()
    {
        var users = await ShopUsers()
            .AsNoTracking()
            .Include(u => u.Branch)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FirstName)
            .ThenBy(u => u.LastName)
            .ToListAsync();

        return Ok(users.Select(ToDto).ToList());
    }

    // =============================================================
    // POST: api/users
    // =============================================================

    [HttpPost]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<ActionResult<StaffUserDto>> CreateStaff([FromBody] CreateStaffRequest request)
    {
        if (ValidateDetails(request.FirstName, request.LastName, request.Email, request.ContactNumber) is string error)
            return BadRequest(new { message = error });

        if (ParseStaffRole(request.Role) is not UserRole role)
            return BadRequest(new { message = "Choose a role: Manager or Florist." });

        if (CallerIsManager)
        {
            if (role != UserRole.Florist)
                return Forbidden("Managers can only create Florist accounts.");

            if (OutsideOwnBranch(request.BranchId))
                return Forbidden(OwnBranchOnlyMessage);
        }

        string username = (request.Username ?? string.Empty).Trim();

        if (username.Length < 3 || username.Length > 100 || username.Any(char.IsWhiteSpace))
            return BadRequest(new { message = "Username must be 3-100 characters with no spaces." });

        if ((request.Password ?? string.Empty).Length < 8)
            return BadRequest(new { message = "The password must be at least 8 characters." });

        // Usernames are unique across all shops, because sign-in does not ask for the shop.
        if (await _db.Users.AnyAsync(u => u.Username == username))
            return Conflict(new { message = $"The username \"{username}\" is already taken." });

        var (branch, branchError) = await ResolveBranchAsync(request.BranchId);
        if (branchError != null)
            return BadRequest(new { message = branchError });

        var (hash, salt) = PasswordHasher.Hash(request.Password!);

        var user = new User
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Username = username,
            Email = (request.Email ?? string.Empty).Trim(),
            ContactNumber = (request.ContactNumber ?? string.Empty).Trim(),
            Role = role,
            TenantId = TenantId,
            BranchId = branch?.BranchId,
            PasswordHash = hash,
            PasswordSalt = salt,
            IsActive = true
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.StaffCreated,
            $"Created {role} account \"{user.Username}\" for {user.FullName}{(branch != null ? $" at {branch.Name}" : "")}.",
            "User", user.UserId);

        user.Branch = branch;
        return CreatedAtAction(nameof(GetStaff), null, ToDto(user));
    }

    // =============================================================
    // PUT: api/users/5
    // =============================================================

    [HttpPut("{id:int}")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<ActionResult<StaffUserDto>> UpdateStaff(int id, [FromBody] UpdateStaffRequest request)
    {
        var user = await ShopUsers().Include(u => u.Branch).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null)
            return NotFound(new { message = "Staff account not found." });

        if (CallerIsManager)
        {
            if (user.Role != UserRole.Florist || ParseStaffRole(request.Role) != UserRole.Florist)
                return Forbidden(FloristsOnlyMessage);

            if (OutsideOwnBranch(user.BranchId) || OutsideOwnBranch(request.BranchId))
                return Forbidden(OwnBranchOnlyMessage);
        }

        if (ValidateDetails(request.FirstName, request.LastName, request.Email, request.ContactNumber) is string error)
            return BadRequest(new { message = error });

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.Email = (request.Email ?? string.Empty).Trim();
        user.ContactNumber = (request.ContactNumber ?? string.Empty).Trim();

        // The Owner's role and branch never change here (one Owner per shop, always shop-wide).
        if (user.Role != UserRole.Owner)
        {
            if (ParseStaffRole(request.Role) is not UserRole role)
                return BadRequest(new { message = "Choose a role: Manager or Florist." });

            var (branch, branchError) = await ResolveBranchAsync(request.BranchId);
            if (branchError != null)
                return BadRequest(new { message = branchError });

            user.Role = role;

            // Shops without branches keep any earlier assignment (it takes effect again after an upgrade).
            if (ShopHasBranches)
            {
                user.BranchId = branch?.BranchId;
                user.Branch = branch;
            }
        }

        await _db.SaveChangesAsync();

        var dto = ToDto(user);
        await _audit.LogAsync(AuditActions.StaffUpdated,
            $"Edited {user.FullName} ({user.Username}): {dto.Role}, {dto.BranchName}.", "User", user.UserId);

        return Ok(dto);
    }

    // =============================================================
    // PUT: api/users/5/status
    // =============================================================

    [HttpPut("{id:int}/status")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<ActionResult<StaffUserDto>> SetStatus(int id, [FromBody] SetUserStatusRequest request)
    {
        var user = await ShopUsers().Include(u => u.Branch).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null)
            return NotFound(new { message = "Staff account not found." });

        if (CallerIsManager && user.Role != UserRole.Florist)
            return Forbidden(FloristsOnlyMessage);

        if (CallerIsManager && OutsideOwnBranch(user.BranchId))
            return Forbidden(OwnBranchOnlyMessage);

        if (user.Role == UserRole.Owner)
            return BadRequest(new { message = "The Owner account cannot be deactivated here. Please contact Florafern." });

        // Takes effect on the user's next request: SessionAuth rejects inactive accounts.
        user.IsActive = request.IsActive;
        await _db.SaveChangesAsync();

        if (!request.IsActive)
            SessionStore.RemoveAllForUser(user.UserId);

        await _audit.LogAsync(AuditActions.StaffStatusChanged,
            $"{(request.IsActive ? "Activated" : "Deactivated")} {user.FullName} ({user.Username}).", "User", user.UserId);

        return Ok(ToDto(user));
    }

    // =============================================================
    // PUT: api/users/5/password
    // =============================================================

    [HttpPut("{id:int}/password")]
    [SessionAuth(UserRole.Owner, UserRole.Manager)]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest request)
    {
        var user = await ShopUsers().FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null)
            return NotFound(new { message = "Staff account not found." });

        if (CallerIsManager && user.Role != UserRole.Florist)
            return Forbidden(FloristsOnlyMessage);

        if (CallerIsManager && OutsideOwnBranch(user.BranchId))
            return Forbidden(OwnBranchOnlyMessage);

        if (user.Role == UserRole.Owner)
            return BadRequest(new { message = "Change your own password in Settings." });

        if (ValidateNewPassword(request.NewPassword) is string passwordError)
            return BadRequest(new { message = passwordError });

        var (hash, salt) = PasswordHasher.Hash(request.NewPassword!);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;

        await _db.SaveChangesAsync();

        // The old password may be known to someone else: end every session signed in with it.
        SessionStore.RemoveAllForUser(user.UserId);

        await _audit.LogAsync(AuditActions.PasswordReset,
            $"Reset the password of {user.FullName} ({user.Username}).", "User", user.UserId);
        return NoContent();
    }

    // =============================================================
    // helpers
    // =============================================================

    private const string FloristsOnlyMessage = "Managers can only manage Florist accounts.";
    private const string OwnBranchOnlyMessage = "You can only manage Florists at your own branch.";

    private UserRole? CurrentRole() =>
        HttpContext.Items.TryGetValue(SessionAuthAttribute.UserRoleKey, out var r) && r is UserRole role ? role : null;

    private bool CallerIsManager => CurrentRole() == UserRole.Manager;

    /// <summary>
    /// True when the caller is tied to one branch (Enterprise staff with an assigned branch) and
    /// branchId is not that branch. "All branches" (null) is outside it too.
    /// </summary>
    private bool OutsideOwnBranch(int? branchId) => _tenant.IsBranchRestricted && branchId != _tenant.BranchId;

    private ObjectResult Forbidden(string message) => StatusCode(StatusCodes.Status403Forbidden, new { message });

    /// <summary>The rule for a password someone else sets (staff reset here, Owner reset by the Super Admin).</summary>
    internal static string? ValidateNewPassword(string? password) =>
        (password ?? string.Empty).Length < 8 ? "The new password must be at least 8 characters." : null;

    private static UserRole? ParseStaffRole(string? role) =>
        Enum.TryParse(role, ignoreCase: true, out UserRole parsed) && StaffRoles.Contains(parsed) ? parsed : null;

    private static string? ValidateDetails(string? first, string? last, string? email, string? contact)
    {
        first = (first ?? string.Empty).Trim();
        last = (last ?? string.Empty).Trim();
        email = (email ?? string.Empty).Trim();
        contact = (contact ?? string.Empty).Trim();

        if (first.Length == 0) return "First name is required.";
        if (first.Length > 100) return "First name must be 100 characters or fewer.";
        if (last.Length == 0) return "Last name is required.";
        if (last.Length > 100) return "Last name must be 100 characters or fewer.";
        if (email.Length > 200) return "Email must be 200 characters or fewer.";
        if (email.Length > 0 && !email.Contains('@')) return "Please enter a valid email address.";
        if (contact.Length > 30) return "Contact number must be 30 characters or fewer.";
        return null;
    }

    /// <summary>
    /// The branch a staff member works at. Shops without the Branching feature always get "all branches".
    /// </summary>
    private async Task<(Branch? Branch, string? Error)> ResolveBranchAsync(int? branchId)
    {
        if (branchId is not int id || !ShopHasBranches)
            return (null, null);

        // Branches are tenant-filtered, so another shop's branch is simply not found.
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.BranchId == id);

        if (branch == null)
            return (null, "Branch not found.");

        if (!branch.IsActive)
            return (null, $"{branch.Name} is inactive. Choose another branch.");

        return (branch, null);
    }

    private StaffUserDto ToDto(User u) => new()
    {
        UserId = u.UserId,
        FirstName = u.FirstName,
        LastName = u.LastName,
        FullName = u.FullName,
        Username = u.Username,
        Email = u.Email,
        ContactNumber = u.ContactNumber,
        Role = u.Role.ToString(),
        IsActive = u.IsActive,
        BranchId = ShopHasBranches ? u.BranchId : null,
        BranchName = ShopHasBranches && u.Branch != null ? u.Branch.Name : "All branches",
        CreatedAt = u.CreatedAt,
        LastLoginAt = u.LastLoginAt
    };
}
