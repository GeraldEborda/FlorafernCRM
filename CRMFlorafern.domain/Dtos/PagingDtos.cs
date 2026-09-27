using System;
using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;

/// <summary>One page of a longer list, plus how many rows match in total.</summary>
public class PagedResult<T>
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public List<T> Items { get; set; } = new();

    /// <summary>1-based.</summary>
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = DefaultPageSize;

    /// <summary>Rows matching the filters, across all pages.</summary>
    public int TotalCount { get; set; }

    public int TotalPages => TotalCount == 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>Clamps requested paging values to something sensible.</summary>
    public static (int Page, int PageSize) Normalize(int? page, int? pageSize) =>
        (Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));
}

/// <summary>A page of sales, with totals over every sale matching the filters (for the summary tiles).</summary>
public class SalesPageDto : PagedResult<SaleListItemDto>
{
    public decimal TotalAmount { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal TotalOutstanding { get; set; }
}
