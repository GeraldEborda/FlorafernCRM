using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Windows.Forms;
using CRMFlorafern.Components;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Forms;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Acknowledgement Receipt of a balance payment or settlement (Credit &amp; Balances): shown right after
    /// the payment is saved, and again from "Receipt" in the customer's payment history. Print, or Save as
    /// PDF (PdfExport). It looks like the sale receipt in NewSaleForm, on screen and on paper.
    /// </summary>
    public class PaymentReceiptForm : Form
    {
        private const int ContentWidth = 412;

        private readonly CreditReceiptDto _receipt;

        /// <param name="justRecorded">True right after saving (shows the "done" check); false for a reprint.</param>
        public PaymentReceiptForm(CreditReceiptDto receipt, bool justRecorded)
        {
            _receipt = receipt;

            BuildUi(justRecorded);
        }

        private static string MethodOf(CreditReceiptDto r) =>
            string.IsNullOrWhiteSpace(r.PaymentMethod) ? "Not recorded" : r.PaymentMethod;

        // =========================================================
        // BUILD
        // =========================================================

        private void BuildUi(bool justRecorded)
        {
            SuspendLayout();

            var r = _receipt;

            Text = "Acknowledgement Receipt";
            Icon = Branding.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = FloraTheme.Regular(9F);

            int y = 20;

            if (justRecorded)
            {
                // The same green check as "Sale Complete!".
                var check = new Panel
                {
                    Size = new Size(64, 64),
                    Location = new Point(24 + (ContentWidth - 64) / 2, y),
                    BackColor = Color.White
                };

                check.Paint += (_, e) =>
                {
                    var g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    using (var brush = new SolidBrush(FloraTheme.SuccessSoft))
                        g.FillEllipse(brush, 0, 0, 63, 63);

                    using var pen = new Pen(FloraTheme.Success, 4f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    };

                    g.DrawLines(pen, new[] { new PointF(19, 33), new PointF(28, 42), new PointF(45, 22) });
                };

                Controls.Add(check);
                y += 74;
            }

            Controls.Add(new Label
            {
                Text = !justRecorded ? "Acknowledgement Receipt" : r.FullySettled ? "Balance Settled!" : "Payment Recorded!",
                Font = FloraTheme.Heading(18F),
                ForeColor = FloraTheme.TextDark,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                Size = new Size(ContentWidth, 36),
                Location = new Point(24, y)
            });
            y += 40;

            Controls.Add(new Label
            {
                Text = string.IsNullOrWhiteSpace(r.BranchName) ? r.ShopName : $"{r.ShopName} {FloraTheme.Bullet} {r.BranchName}",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                Size = new Size(ContentWidth, 20),
                Location = new Point(24, y)
            });
            y += 34;

            var rows = new Panel { Location = new Point(24, y), Width = ContentWidth, BackColor = Color.White };
            int rowY = 0;

            NewSaleForm.AddRow(rows, ref rowY, "Receipt no.", r.ReceiptNumber);
            NewSaleForm.AddRow(rows, ref rowY, "Date", r.Date.ToLocalTime().ToString("MMMM d, yyyy h:mm tt"));
            NewSaleForm.AddRow(rows, ref rowY, "Customer", r.CustomerName);

            if (!string.IsNullOrWhiteSpace(r.CustomerContact))
                NewSaleForm.AddRow(rows, ref rowY, "Contact", r.CustomerContact);

            NewSaleForm.AddRow(rows, ref rowY, "Balance before", FloraTheme.Money(r.BalanceBefore), separatorBefore: true);
            NewSaleForm.AddRow(rows, ref rowY, "Payment method", MethodOf(r));
            NewSaleForm.AddRow(rows, ref rowY, "Amount paid", FloraTheme.Money(r.Amount), bold: true, valueColor: FloraTheme.Success);

            if (r.FullySettled)
                NewSaleForm.AddRow(rows, ref rowY, "Remaining balance", "FULLY SETTLED", bold: true, valueColor: FloraTheme.Success);
            else
                NewSaleForm.AddRow(rows, ref rowY, "Remaining balance", FloraTheme.Money(r.BalanceAfter), bold: true, valueColor: FloraTheme.Warning);

            if (!string.IsNullOrWhiteSpace(r.Note))
                NewSaleForm.AddRow(rows, ref rowY, "Note", r.Note!, separatorBefore: true);

            NewSaleForm.AddRow(rows, ref rowY, "Recorded by", string.IsNullOrWhiteSpace(r.RecordedBy) ? FloraTheme.Dash : r.RecordedBy,
                separatorBefore: string.IsNullOrWhiteSpace(r.Note));

            rows.Height = rowY;
            Controls.Add(rows);
            y += rowY + 4;

            Controls.Add(new Label
            {
                Text = "Thank you for your payment!",
                ForeColor = FloraTheme.TextMuted,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                Size = new Size(ContentWidth, 20),
                Location = new Point(24, y)
            });
            y += 36;

            // ---- Print | Save as PDF | Done ----

            var btnPrint = PageKit.Button("Print", 110);
            btnPrint.Size = new Size(110, 42);
            btnPrint.Location = new Point(24, y);
            btnPrint.Click += (_, _) => Print();

            var btnPdf = PageKit.Button("Save as PDF", 130);
            btnPdf.Size = new Size(130, 42);
            btnPdf.Location = new Point(24 + 110 + 10, y);
            btnPdf.Click += (_, _) => PdfExport.Export(this, CreateDocument, r.ReceiptNumber + ".pdf", "receipt");

            var btnDone = PageKit.Button("Done", 140, primary: true);
            btnDone.Size = new Size(140, 42);
            btnDone.Location = new Point(24 + ContentWidth - 140, y);
            btnDone.DialogResult = DialogResult.OK;

            Controls.Add(btnPrint);
            Controls.Add(btnPdf);
            Controls.Add(btnDone);

            AcceptButton = btnDone;
            CancelButton = btnDone;

            ClientSize = new Size(ContentWidth + 48, y + 42 + 22);

            ResumeLayout(false);
            PerformLayout();
        }

        // =========================================================
        // PRINT + PDF (one page, laid out like the sale receipt)
        // =========================================================

        private void Print()
        {
            using var document = CreateDocument(null);
            PdfExport.Preview(this, document, 820, 720);
        }

        /// <summary>Writes the receipt to a PDF file without asking anything.</summary>
        public void SaveAsPdf(string path) => PdfExport.Save(CreateDocument, path);

        private PrintDocument CreateDocument(string? printerName)
        {
            var receipt = _receipt;
            var document = new PrintDocument { DocumentName = receipt.ReceiptNumber };

            if (printerName != null)
                document.PrinterSettings.PrinterName = printerName;

            document.PrintPage += (_, e) =>
            {
                var g = e.Graphics;
                if (g == null)
                    return;

                using var title = new Font("Georgia", 16F, FontStyle.Bold);
                using var bold = new Font("Segoe UI", 10F, FontStyle.Bold);
                using var normal = new Font("Segoe UI", 10F);
                using var small = new Font("Segoe UI", 8.5F);

                float x = 60;
                float y = 60;

                // The customer's receipt carries the shop's own name, not the CRM's.
                string shopName = string.IsNullOrWhiteSpace(receipt.ShopName) ? "Acknowledgement Receipt" : receipt.ShopName;

                g.DrawString(shopName, title, Brushes.Black, x, y);
                y += 34;

                if (!string.IsNullOrWhiteSpace(receipt.BranchName))
                {
                    g.DrawString(receipt.BranchName, small, Brushes.Gray, x, y);
                    y += 20;
                }

                g.DrawString("Acknowledgement Receipt", bold, Brushes.Black, x, y);
                y += 26;
                g.DrawString($"{receipt.ReceiptNumber}    {receipt.Date.ToLocalTime():MMMM d, yyyy h:mm tt}", small, Brushes.Gray, x, y);
                y += 22;
                g.DrawString($"Customer: {receipt.CustomerName}", normal, Brushes.Black, x, y);
                y += 22;

                if (!string.IsNullOrWhiteSpace(receipt.CustomerContact))
                {
                    g.DrawString($"Contact: {receipt.CustomerContact}", normal, Brushes.Black, x, y);
                    y += 22;
                }

                y += 8;
                g.DrawLine(Pens.Gray, x, y, x + 470, y);
                y += 10;

                void Row(string caption, string value, Font font)
                {
                    g.DrawString(caption, font, Brushes.Black, x, y);
                    g.DrawString(value, font, Brushes.Black, x + 330, y);
                    y += 22;
                }

                Row("Balance before", FloraTheme.Money(receipt.BalanceBefore), normal);
                Row("Payment method", MethodOf(receipt), normal);
                Row("Amount paid", FloraTheme.Money(receipt.Amount), bold);
                Row("Remaining balance", receipt.FullySettled ? "FULLY SETTLED" : FloraTheme.Money(receipt.BalanceAfter), bold);

                y += 8;
                g.DrawLine(Pens.Gray, x, y, x + 470, y);
                y += 12;

                if (!string.IsNullOrWhiteSpace(receipt.Note))
                {
                    g.DrawString($"Note: {receipt.Note}", small, Brushes.Gray, new RectangleF(x, y, 470, 34));
                    y += 36;
                }

                string by = string.IsNullOrWhiteSpace(receipt.RecordedBy) ? string.Empty : $"Recorded by {receipt.RecordedBy}. ";
                g.DrawString($"{by}Thank you for your payment!", small, Brushes.Gray, x, y);

                e.HasMorePages = false;
            };

            return document;
        }
    }
}
