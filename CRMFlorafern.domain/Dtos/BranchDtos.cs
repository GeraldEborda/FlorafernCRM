using System;

namespace CRMFlorafern.domain.Dtos;

// Branch management for Enterprise shops (Feature.Branching).

public class BranchDto
{
    public int BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public bool IsMain { get; set; }
    public bool IsActive { get; set; }
    public int StaffCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SaveBranchRequest
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
}

public class AssignBranchRequest
{
    /// <summary>Null = the user can work in all branches.</summary>
    public int? BranchId { get; set; }
}
