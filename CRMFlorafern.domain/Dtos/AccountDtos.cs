using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/AccountDtos.cs

public class ProfileDto
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool TermsAgreed { get; set; }
    public DateTime? TermsAgreedAt { get; set; }
}

public class UpdateProfileRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? ContactNumber { get; set; }
}

public class ChangePasswordRequest
{
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmPassword { get; set; }
}

public class TermsDto
{
    public string Version { get; set; } = string.Empty;
    public string EffectiveDate { get; set; } = string.Empty;
    public List<TermsSectionDto> Sections { get; set; } = new();
    public bool TermsAgreed { get; set; }
    public DateTime? TermsAgreedAt { get; set; }
}

public class TermsSectionDto
{
    public string Heading { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
}
