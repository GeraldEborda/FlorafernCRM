using System;
using System.ComponentModel;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CRMFlorafern
{
    /// <summary>
    /// Saves anything that can be printed as a PDF, by printing it to Windows' built-in
    /// "Microsoft Print to PDF" printer - so the PDF is exactly the printout and no PDF library is needed.
    /// Used by the reports (ReportPrinter) and the payment receipt (PaymentReceiptForm).
    ///
    ///   PdfExport.Export(this, printer => CreateDocument(printer), "OR-2026-000123.pdf", "receipt");
    /// </summary>
    public static class PdfExport
    {
        public const string PrinterName = "Microsoft Print to PDF";

        /// <summary>
        /// Asks where to save, then writes the PDF. True when the file was saved.
        /// createDocument gets the printer to use, so it can choose its page settings (landscape) for that printer.
        /// what: "report" or "receipt", for the messages.
        /// </summary>
        public static bool Export(IWin32Window owner, Func<string, PrintDocument> createDocument, string suggestedFileName, string what)
        {
            if (!PrinterSettings.InstalledPrinters.Cast<string>().Contains(PrinterName))
            {
                MessageBox.Show(owner,
                    $"This computer does not have the \"{PrinterName}\" printer, which is needed to save a PDF.\n\n" +
                    "Turn it on in Windows: Settings > Apps > Optional features > More Windows features > " +
                    $"\"{PrinterName}\". Until then, use Print.",
                    "Save as PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            using var dialog = new SaveFileDialog
            {
                Title = $"Save {what} as PDF",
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
                Save(createDocument, dialog.FileName);
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(owner,
                    "You do not have permission to save in that folder. Please choose another folder.",
                    "Save as PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex) when (ex is IOException or InvalidPrinterException or Win32Exception)
            {
                MessageBox.Show(owner,
                    "The PDF could not be saved. If a file with that name is open in a PDF viewer, close it and try again.\n\n" + ex.Message,
                    "Save as PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }

            MessageBox.Show(owner, $"The {what} was saved as a PDF.", "Save as PDF",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        /// <summary>Writes the PDF file (replacing it), without asking anything.</summary>
        public static void Save(Func<string, PrintDocument> createDocument, string path)
        {
            // Fails here, with a clear error, when the old file is still open in a viewer.
            if (File.Exists(path))
                File.Delete(path);

            using (var document = createDocument(PrinterName))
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

        /// <summary>Shows the print preview (its toolbar prints to the chosen printer).</summary>
        public static void Preview(IWin32Window owner, PrintDocument document, int width, int height)
        {
            try
            {
                using var preview = new PrintPreviewDialog
                {
                    Document = document,
                    Width = width,
                    Height = height
                };

                preview.ShowDialog(owner);
            }
            catch (InvalidPrinterException)
            {
                MessageBox.Show(owner,
                    "No printer is set up on this computer. Add a printer in Windows Settings, or save it as a PDF.",
                    "Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
