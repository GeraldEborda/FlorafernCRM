using System.Collections.Generic;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/ReportDtos.cs

/// <summary>
/// One generated report: 4 summary tiles, a chart and a table.
/// Every report has the same shape, so one screen can show, export and print all of them.
/// </summary>
public class ReportResultDto
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;

    public List<ReportStatDto> Stats { get; set; } = new();

    public string ChartTitle { get; set; } = string.Empty;

    /// <summary>"bar" or "line".</summary>
    public string ChartKind { get; set; } = "bar";

    /// <summary>True when the chart values are pesos (labels get the peso sign).</summary>
    public bool ChartIsMoney { get; set; }

    public List<ReportPointDto> ChartPoints { get; set; } = new();

    public List<ReportColumnDto> Columns { get; set; } = new();

    /// <summary>Each row has one text cell per column.</summary>
    public List<List<string>> Rows { get; set; } = new();

    /// <summary>A short explanation shown under the table (for example how a number is calculated).</summary>
    public string Note { get; set; } = string.Empty;
}

public class ReportStatDto
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class ReportPointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
}

public class ReportColumnDto
{
    public string Header { get; set; } = string.Empty;
    public bool RightAligned { get; set; }

    /// <summary>Money or count column: CSV export writes it as a plain number.</summary>
    public bool Numeric { get; set; }
}
