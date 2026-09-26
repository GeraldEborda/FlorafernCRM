using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/FeedbackDtos.cs

public class FeedbackSummaryDto
{
    public int Open { get; set; }
    public int InProgress { get; set; }
    public int Resolved { get; set; }
    public int Total { get; set; }
    public int Complaints { get; set; }
    public List<FeedbackListItemDto> Items { get; set; } = new();
}

public class FeedbackListItemDto
{
    public int FeedbackId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Resolution { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime? ResolvedAt { get; set; }
    public string? ResolvedByName { get; set; }
}

public class CreateFeedbackRequest
{
    public string? Type { get; set; }
    public string? Subject { get; set; }
    public string? Message { get; set; }
    public string? ContactName { get; set; }
    public string? ContactNumber { get; set; }
    public int? CustomerId { get; set; }
}

public class UpdateFeedbackStatusRequest
{
    public string? Status { get; set; }
    public string? Resolution { get; set; }
}
