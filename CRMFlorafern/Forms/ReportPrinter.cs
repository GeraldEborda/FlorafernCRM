using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern
{
    /// <summary>
    /// Prints a generated report, or saves it as a PDF. Both use the same page drawing, so the PDF looks
    /// exactly like the printout: brand, title, period, who generated it and when, the summary, the table,
    /// and "Page 1 of 3" at the bottom of every page. Used by Reports (shops) and Platform Reports (Super Admin).
    ///
    ///   var printer = new ReportPrinter(report, "Bloom Corner · Florafern CRM", "Grace Tan (Owner)");
    ///   printer.Preview(this);
    ///   printer.ExportPdf(this, ReportPrinter.FileName(report.Title, "20260101_20260930"));
    ///
    /// The PDF is made by printing to Windows' built-in "Microsoft Print to PDF" printer, so no PDF
    /// library is needed.
    /// </summary>
    public sealed class ReportPrinter
    {
        public const string PdfPrinterName = "Microsoft Print to PDF";

        private const float RowHeight = 20f;
        private const float HeaderRowHeight = RowHeight + 2f;   // the column headers and the line under them
        private const float NoteRoom = 20f;                      // kept free under the table for the note

        private readonly ReportResultDto _report;
        private readonly string _brand;
        private readonly string _generatedBy;
        private readonly DateTime _generatedAt = DateTime.Now;

        public ReportPrinter(ReportResultDto report, string brand, string generatedBy)
        {
            _report = report;
            _brand = brand;
            _generatedBy = generatedBy;
        }

        // =========================================================
        // TABLE (shared with the screens' grids)
        // =========================================================

        /// <summary>Relative column widths, from the longest text in each column.</summary>
        public static float[] ColumnWeights(ReportResultDto r)
        {
            var weights = new float[r.Columns.Count];

            for (int j = 0; j < weights.Length; j++)
            {
                int longest = r.Columns[j].Header.Length;

                foreach (var row in r.Rows.Take(200))
                {
                    if (j < row.Count)
                        longest = Math.Max(longest, row[j].Length);
                }

                weights[j] = Math.Max(10, Math.Min(60, longest));
            }

            return weights;
        }

        /// <summary>Shows the report's columns and rows in a grid.</summary>
        public static void FillGrid(DataGridView grid, ReportResultDto r)
        {
            grid.SuspendLayout();
            grid.Columns.Clear();
            grid.Rows.Clear();

            var weights = ColumnWeights(r);

            for (int j = 0; j < r.Columns.Count; j++)
            {
                var col = new DataGridViewTextBoxColumn
                {
                    Name = "c" + j,
                    HeaderText = r.Columns[j].Header.ToUpperInvariant(),
                    FillWeight = weights[j],
                    MinimumWidth = 70,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                };

                var align = r.Columns[j].RightAligned
                    ? DataGridViewContentAlignment.MiddleRight
                    : DataGridViewContentAlignment.MiddleLeft;

                col.DefaultCellStyle.Alignment = align;
                col.HeaderCell.Style.Alignment = align;

                grid.Columns.Add(col);
            }

            foreach (var row in r.Rows)
                grid.Rows.Add(row.Cast<object>().ToArray());

            grid.ClearSelection();
            grid.ResumeLayout();
        }

        /// <summary>"Daily Sales" + "20260101_20260930" -> "Daily_Sales_20260101_20260930.pdf".</summary>
        public static string FileName(string title, string suffix)
        {
            string safe = new string(title.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
            return $"{safe}_{suffix}.pdf";
        }

        // =========================================================
        // PRINT
        // =========================================================

        /// <summary>Shows the print preview (its toolbar prints to the chosen printer).</summary>
        public void Preview(IWin32Window owner)
        {
            try
            {
                using var document = CreateDocument(null);
                using var preview = new PrintPreviewDialog
                {
                    Document = document,
                    Width = 1000,
                    Height = 760
                };

                preview.ShowDialog(owner);
            }
            catch (InvalidPrinterException)
            {
                MessageBox.Show(owner,
                    "No printer is set up on this computer. Add a printer in Windows Settings, or use Export PDF.",
                    "Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // =========================================================
        // EXPORT PDF
        // =========================================================

        /// <summary>Asks where to save, then writes the PDF. True when the file was saved.</summary>
        public bool ExportPdf(IWin32Window owner, string suggestedFileName)
        {
            if (!PrinterSettings.InstalledPrinters.Cast<string>().Contains(PdfPrinterName))
            {
                MessageBox.Show(owner,
                    $"This computer does not have the \"{PdfPrinterName}\" printer, which is needed to save a PDF.\n\n" +
                    "Turn it on in Windows: Settings > Apps > Optional features > More Windows features > " +
                    $"\"{PdfPrinterName}\". Until then, use Print.",
                    "Export PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            using var dialog = new SaveFileDialog
            {
                Title = "Export report as PDF",
                Filter = "PDF file (*.pdf)|*.pdf",
                DefaultExt = "pdf",
                AddExtension = true,
                FileName = suggestedFileName
            };

            if (dialog.ShowDialog(owner) != DialogResult.OK)
                return false;

            Cursor.Current = Cursors.WaitCursor;

            try
            {
                SaveAsPdf(dialog.FileName);
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(owner,
                    "You do not have permission to save in that folder. Please choose another folder.",
                    "Export PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex) when (ex is IOException or InvalidPrinterException or Win32Exception)
            {
                MessageBox.Show(owner,
                    "The PDF could not be saved. If a file with that name is open in a PDF viewer, close it and try again.\n\n" + ex.Message,
                    "Export PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }

            MessageBox.Show(owner, "The report was saved as a PDF.", "Export PDF",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        /// <summary>Writes the report to a PDF file (replacing it), without asking anything.</summary>
        public void SaveAsPdf(string path)
        {
            // Fails here, with a clear error, when the old file is still open in a viewer.
            if (File.Exists(path))
                File.Delete(path);

            using (var document = CreateDocument(PdfPrinterName))
            {
                document.PrinterSettings.PrintToFile = true;
                document.PrinterSettings.PrintFileName = path;
                document.PrintController = new StandardPrintController();   // no "Printing page 1..." window
                document.Print();
            }

            // Windows finishes writing the file a moment after Print() returns.
            for (int i = 0; i < 100; i++)
            {
                var file = new FileInfo(path);
                if (file.Exists && file.Length > 0)
                    return;

                Thread.Sleep(100);
            }

            throw new IOException("Windows did not create the PDF file.");
        }

        // =========================================================
        // PAGE DRAWING
        // =========================================================

        private PrintDocument CreateDocument(string? printerName)
        {
            var report = _report;
            int rowIndex = 0;
            int page = 0;
            int pageCount = 1;
            float[]? widths = null;

            var document = new PrintDocument { DocumentName = report.Title };

            // The printer first: the page settings (landscape) belong to the chosen printer.
            if (printerName != null)
                document.PrinterSettings.PrinterName = printerName;

            document.DefaultPageSettings.Landscape = report.Columns.Count > 5;

            document.BeginPrint += (_, _) =>
            {
                rowIndex = 0;
                page = 0;
                widths = null;
            };

            document.PrintPage += (_, e) =>
            {
                var g = e.Graphics;
                if (g == null)
                    return;

                var margin = e.MarginBounds;
                float y = margin.Top;
                page++;

                using var titleFont = new Font("Georgia", 16F, FontStyle.Bold);
                using var bold = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var normal = new Font("Segoe UI", 9F);
                using var small = new Font("Segoe UI", 8F);

                using var leftFormat = new StringFormat
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                };

                using var rightFormat = new StringFormat
                {
                    Alignment = StringAlignment.Far,
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap,
                    LineAlignment = StringAlignment.Center
                };

                // Rows that fit under a table starting at this height.
                int RowsThatFit(float top) =>
                    Math.Max(1, (int)((margin.Bottom - NoteRoom - top - HeaderRowHeight) / RowHeight));

                if (page == 1)
                {
                    g.DrawString(_brand, small, Brushes.Gray, margin.Left, y);
                    y += 18;
                    g.DrawString(report.Title, titleFont, Brushes.Black, margin.Left, y);
                    y += 32;

                    if (!string.IsNullOrWhiteSpace(report.Subtitle))
                    {
                        g.DrawString(report.Subtitle, normal, Brushes.Gray, margin.Left, y);
                        y += 20;
                    }

                    g.DrawString($"Generated by {_generatedBy} on {_generatedAt:MMM d, yyyy h:mm tt}",
                        small, Brushes.Gray, margin.Left, y);
                    y += 22;

                    g.DrawString(
                        string.Join("      ", report.Stats.Select(s => $"{s.Label}: {s.Value}")),
                        small, Brushes.Black, margin.Left, y);
                    y += 28;

                    int afterFirstPage = Math.Max(0, report.Rows.Count - RowsThatFit(y));
                    pageCount = 1 + (int)Math.Ceiling(afterFirstPage / (double)RowsThatFit(margin.Top));
                }

                widths ??= ColumnWidths(g, report, bold, normal, margin.Width);

                void DrawRow(IList<string> cells, Font font, bool isHeader)
                {
                    float x = margin.Left;

                    for (int j = 0; j < widths.Length; j++)
                    {
                        string text = j < cells.Count ? cells[j] : string.Empty;

                        g.DrawString(
                            isHeader ? text.ToUpperInvariant() : text,
                            font,
                            Brushes.Black,
                            new RectangleF(x + 2, y, widths[j] - 6, RowHeight),
                            report.Columns[j].RightAligned ? rightFormat : leftFormat);

                        x += widths[j];
                    }

                    y += RowHeight;

                    if (isHeader)
                    {
                        g.DrawLine(Pens.Black, margin.Left, y, margin.Right, y);
                        y += 2;
                    }
                    else
                    {
                        g.DrawLine(Pens.LightGray, margin.Left, y, margin.Right, y);
                    }
                }

                int fit = RowsThatFit(y);

                DrawRow(report.Columns.Select(c => c.Header).ToList(), bold, true);

                for (int i = 0; i < fit && rowIndex < report.Rows.Count; i++)
                {
                    DrawRow(report.Rows[rowIndex], normal, false);
                    rowIndex++;
                }

                if (report.Rows.Count == 0)
                {
                    g.DrawString("Nothing to show for this report.", normal, Brushes.Gray, margin.Left, y + 6);
                    y += RowHeight + 6;
                }

                if (rowIndex >= report.Rows.Count && !string.IsNullOrWhiteSpace(report.Note))
                    g.DrawString(report.Note, small, Brushes.Gray, new RectangleF(margin.Left, y + 8, margin.Width, 30));

                // Footer, in the bottom margin.
                float footerY = margin.Bottom + 32;
                using var footerRight = new StringFormat { Alignment = StringAlignment.Far };

                g.DrawString($"{_brand}  -  {report.Title}", small, Brushes.Gray, margin.Left, footerY);
                g.DrawString($"Page {page} of {pageCount}", small, Brushes.Gray,
                    new RectangleF(margin.Left, footerY, margin.Width, 16), footerRight);

                e.HasMorePages = rowIndex < report.Rows.Count;
            };

            return document;
        }

        /// <summary>
        /// Column widths on paper, from the measured text: every column gets the room its widest text
        /// needs (so short columns such as dates are never cut off), and the table always spans the page.
        /// When the text needs more than the page, only the widest column gives way (its long texts end in "...").
        /// </summary>
        private static float[] ColumnWidths(Graphics g, ReportResultDto r, Font headerFont, Font cellFont, float tableWidth)
        {
            const float cellPadding = 12f;
            var widths = new float[r.Columns.Count];

            if (widths.Length == 0)
                return widths;

            for (int j = 0; j < widths.Length; j++)
            {
                float widest = g.MeasureString(r.Columns[j].Header.ToUpperInvariant(), headerFont).Width;

                foreach (var row in r.Rows.Take(200))
                {
                    if (j < row.Count)
                        widest = Math.Max(widest, g.MeasureString(row[j], cellFont).Width);
                }

                widths[j] = widest + cellPadding;
            }

            float over = widths.Sum() - tableWidth;

            if (over > 0)
            {
                int widestColumn = Array.IndexOf(widths, widths.Max());
                widths[widestColumn] = Math.Max(80f, widths[widestColumn] - over);
            }

            // Stretch (or, if one column could not give enough, shrink) to exactly the page width.
            float scale = tableWidth / widths.Sum();
            return widths.Select(w => w * scale).ToArray();
        }
    }
}
