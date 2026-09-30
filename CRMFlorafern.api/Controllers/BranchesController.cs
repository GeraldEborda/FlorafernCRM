using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.api.Staff;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers;

/// <summary>
/// Branch management for Enterprise shops. Owner and Manager can view; only the Owner can add,
/// edit, (de)activate branches and move staff between branches.
/// </summary>
[ApiController]
[Route("api/branches")]
[SessionAuth(UserRole.Owner, UserRole.Manager)]
[RequireFeature(Feature.Branching)]
public class BranchesController : ControllerBase
{
    private readonly TenantDbContext _db;       // the shop's branches (its own database)
    private readonly MasterDbContext _master;   // the staff accounts (master database)
    private readonly ITenantContext _tenant;
    private readonly AuditLogger _audit;

    public BranchesController(TenantDbContext db, MasterDbContext master, ITenantContext tenant, AuditLogger audit)
    {
        _db = db;
        _master = master;
        _tenant = tenant;
        _audit = audit;
    }

    // =============================================================
    // GET: api/branches
    // =============================================================

    [HttpGet]
    public async Task<ActionResult<List<BranchDto>>> GetBranches()
    {
        int tenantId = _tenant.TenantId!.Value;

        var staffPerBranch = await _master.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.IsActive && u.BranchId != null)
            .GroupBy(u => u.BranchId!.Value)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count);

        var branches = await _db.Branches
            .AsNoTracking()
            .OrderByDescending(b => b.IsMain)
            .ThenBy(b => b.Name)
            .ToListAsync();

        return Ok(branches.Select(b => ToDto(b, staffPerBranch.GetValueOrDefault(b.BranchId))).ToList());
    }

    // =============================================================
    // POST: api/branches
    // =============================================================

    [HttpPost]
    [SessionAuth(UserRole.Owner)]
    public async Task<ActionResult<BranchDto>> CreateBranch([FromBody] SaveBranchRequest request)
    {
        if (Validate(request) is string error)
            return BadRequest(new { message = error });

        string name = request.Name.Trim();

        if (await _db.Branches.AnyAsync(b => b.Name == name))
            return Conflict(new { message = $"There is already a branch called \"{name}\"." });

        var branch = new Branch
        {
            Name = name,
            Address = request.Address.Trim(),
            ContactNumber = request.ContactNumber.Trim(),
            IsMain = false,
            IsActive = true
        };

        _db.Branches.Add(branch);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.BranchCreated, $"Added {branch.Name}.", "Branch", branch.BranchId);

        return CreatedAtAction(nameof(GetBranches), null, ToDto(branch, 0));
    }

    // =============================================================
    // PUT: api/branches/5
    // =============================================================

    [HttpPut("{id:int}")]
    [SessionAuth(UserRole.Owner)]
    public async Task<ActionResult<BranchDto>> UpdateBranch(int id, [FromBody] SaveBranchRequest request)
    {
        if (Validate(request) is string error)
            return BadRequest(new { message = error });

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.BranchId == id);
        if (branch == null)
            return NotFound(new { message = "Branch not found." });

        string name = request.Name.Trim();

        if (await _db.Branches.AnyAsync(b => b.Name == name && b.BranchId != id))
            return Conflict(new { message = $"There is already a branch called \"{name}\"." });

        string oldName = branch.Name;

        branch.Name = name;
        branch.Address = request.Address.Trim();
        branch.ContactNumber = request.ContactNumber.Trim();

        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.BranchUpdated,
            oldName == name ? $"Edited the details of {name}." : $"Edited {oldName} (now {name}).", "Branch", id);

        return Ok(ToDto(branch, await StaffCountAsync(id)));
    }

    // =============================================================
    // PUT: api/branches/5/status
    // =============================================================

    [HttpPut("{id:int}/status")]
    [SessionAuth(UserRole.Owner)]
    public async Task<ActionResult<BranchDto>> SetStatus(int id, [FromBody] SetBranchStatusRequest request)
    {
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.BranchId == id);
        if (branch == null)
            return NotFound(new { message = "Branch not found." });

        int staff = await StaffCountAsync(id);

        if (!request.IsActive)
        {
            if (branch.IsMain)
                return BadRequest(new { message = "The main branch cannot be deactivated." });

            if (staff > 0)
                return BadRequest(new
                {
                    message = $"{staff} staff account{(staff == 1 ? " is" : "s are")} assigned to this branch. " +
                              "Move them to another branch first."
                });
        }

        branch.IsActive = request.IsActive;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.BranchStatusChanged,
            $"{(request.IsActive ? "Activated" : "Deactivated")} {branch.Name}.", "Branch", id);

        return Ok(ToDto(branch, staff));
    }

    // =============================================================
    // GET: api/branches/staff
    // =============================================================

    [HttpGet("staff")]
    [SessionAuth(UserRole.Owner)]
    public async Task<ActionResult<List<StaffBranchDto>>> GetStaff()
    {
        int tenantId = _tenant.TenantId!.Value;

        // The master database holds every shop's accounts, so limit to this shop explicitly.
        var staff = await _master.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FirstName)
            .Select(u => new StaffBranchDto
            {
                UserId = u.UserId,
                FullName = (u.FirstName + " " + u.LastName).Trim(),
                Username = u.Username,
                Role = u.Role.ToString(),
                IsActive = u.IsActive,
                BranchId = u.BranchId
            })
            .ToListAsync();

        // Branch names come from the shop's own database (no join across the two databases).
        var branchNames = await _db.Branches.AsNoTracking().ToDictionaryAsync(b => b.BranchId, b => b.Name);

        foreach (var member in staff)
            member.BranchName = member.BranchId is int b && branchNames.TryGetValue(b, out var name) ? name : "All branches";

        return Ok(staff);
    }

    // =============================================================
    // PUT: api/branches/staff/5   (assign a staff account to a branch)
    // =============================================================

    [HttpPut("staff/{userId:int}")]
    [SessionAuth(UserRole.Owner)]
    public async Task<ActionResult<StaffBranchDto>> AssignStaff(int userId, [FromBody] AssignBranchRequest request)
    {
        int tenantId = _tenant.TenantId!.Value;

        var user = await _master.Users.FirstOrDefaultAsync(u => u.UserId == userId && u.TenantId == tenantId);
        if (user == null)
            return NotFound(new { message = "Staff account not found." });

        if (user.Role == UserRole.Owner && request.BranchId != null)
            return BadRequest(new { message = "Owners always work across all branches." });

        // Same checks, assignment and audit entry as editing the staff member on the Users screen.
        var (branch, branchError) = await StaffBranches.ResolveAsync(_db, request.BranchId);
        if (branchError != null)
            return BadRequest(new { message = branchError });

        StaffBranches.Assign(user, branch);
        await _master.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.StaffUpdated,
            StaffBranches.AuditDetails(user, branch?.Name ?? "All branches"), "User", user.UserId);

        return Ok(new StaffBranchDto
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Username = user.Username,
            Role = user.Role.ToString(),
            IsActive = user.IsActive,
            BranchId = user.BranchId,
            BranchName = branch?.Name ?? "All branches"
        });
    }

    // =============================================================
    // helpers
    // =============================================================

    private static string? Validate(SaveBranchRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
            return "Branch name is required.";

        if (request.Name.Trim().Length > 100)
            return "Branch name must be 100 characters or fewer.";

        if ((request.Address ?? string.Empty).Trim().Length > 300)
            return "Address must be 300 characters or fewer.";

        if ((request.ContactNumber ?? string.Empty).Trim().Length > 30)
            return "Contact number must be 30 characters or fewer.";

        request.Address ??= string.Empty;
        request.ContactNumber ??= string.Empty;
        return null;
    }

    private Task<int> StaffCountAsync(int branchId)
    {
        int tenantId = _tenant.TenantId!.Value;
        return _master.Users.CountAsync(u => u.TenantId == tenantId && u.IsActive && u.BranchId == branchId);
    }

    private static BranchDto ToDto(Branch b, int staffCount) => new()
    {
        BranchId = b.BranchId,
        Name = b.Name,
        Address = b.Address,
        ContactNumber = b.ContactNumber,
        IsMain = b.IsMain,
        IsActive = b.IsActive,
        StaffCount = staffCount,
        CreatedAt = b.CreatedAt
    };
}
