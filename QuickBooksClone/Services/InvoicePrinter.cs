using QuickBooksClone.Core.Models;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickBooksClone.Services
{
    /// <summary>
    /// Renders invoices as a professional FlowDocument (company logo, header,
    /// bill-to, line table, totals) for printing - choose "Microsoft Print to
    /// PDF" in the dialog to save a PDF. Also composes emails via the default
    /// mail client.
    /// </summary>
    public static class InvoicePrinter
    {
        public static void Print(Invoice invoice, CompanySettings settings)
        {
            var printDialog = new PrintDialog();
            if (printDialog.ShowDialog() != true) return;

            var document = BuildDocument(invoice, settings);
            document.PageWidth = printDialog.PrintableAreaWidth;
            document.PageHeight = printDialog.PrintableAreaHeight;
            document.ColumnWidth = printDialog.PrintableAreaWidth;
            document.PagePadding = new Thickness(50);

            printDialog.PrintDocument(
                ((IDocumentPaginatorSource)document).DocumentPaginator,
                $"Invoice {invoice.InvoiceNumber}");
        }

        /// <summary>
        /// Opens the default mail client with a pre-filled invoice email.
        /// (mailto: cannot attach files - print the invoice to PDF first and
        /// attach it in the mail client.)
        /// </summary>
        public static void Email(Invoice invoice, CompanySettings settings)
        {
            string to = Uri.EscapeDataString(invoice.Customer?.Email ?? string.Empty);
            string subject = Uri.EscapeDataString(
                $"Invoice {invoice.InvoiceNumber} from {settings.CompanyName}");
            string body = Uri.EscapeDataString(
                $"Dear {invoice.Customer?.ContactName ?? invoice.Customer?.CompanyName},\n\n" +
                $"Please find attached invoice {invoice.InvoiceNumber} dated {invoice.InvoiceDate:d}.\n\n" +
                $"Amount due: {invoice.Balance:C}\n" +
                $"Due date: {invoice.DueDate:d}\n\n" +
                $"Thank you for your business!\n\n" +
                $"{settings.CompanyName}\n{settings.Address}");

            Process.Start(new ProcessStartInfo
            {
                FileName = $"mailto:{to}?subject={subject}&body={body}",
                UseShellExecute = true
            });
        }

        private static FlowDocument BuildDocument(Invoice invoice, CompanySettings settings)
        {
            var document = new FlowDocument
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11
            };

            // ---- Header: logo + company block on the left, INVOICE block on the right
            var headerTable = new Table { CellSpacing = 0 };
            headerTable.Columns.Add(new TableColumn { Width = new GridLength(3, GridUnitType.Star) });
            headerTable.Columns.Add(new TableColumn { Width = new GridLength(2, GridUnitType.Star) });
            var headerGroup = new TableRowGroup();
            var headerRow = new TableRow();

            var companyCell = new TableCell();
            if (!string.IsNullOrWhiteSpace(settings.LogoPath) && File.Exists(settings.LogoPath))
            {
                try
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(settings.LogoPath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();

                    companyCell.Blocks.Add(new BlockUIContainer(new Image
                    {
                        Source = bitmap,
                        MaxHeight = 70,
                        MaxWidth = 220,
                        HorizontalAlignment = HorizontalAlignment.Left
                    }));
                }
                catch
                {
                    // Bad logo file - skip it rather than fail the whole invoice
                }
            }
            companyCell.Blocks.Add(new Paragraph(new Run(settings.CompanyName))
            {
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 4, 0, 0)
            });
            if (!string.IsNullOrWhiteSpace(settings.Address))
                companyCell.Blocks.Add(new Paragraph(new Run(settings.Address))
                {
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(0)
                });
            headerRow.Cells.Add(companyCell);

            var invoiceCell = new TableCell { TextAlignment = TextAlignment.Right };
            invoiceCell.Blocks.Add(new Paragraph(new Run("INVOICE"))
            {
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x2C, 0x3E, 0x50)),
                Margin = new Thickness(0)
            });
            invoiceCell.Blocks.Add(new Paragraph
            {
                Margin = new Thickness(0, 6, 0, 0),
                Inlines =
                {
                    new Run($"Invoice #: {invoice.InvoiceNumber}\n"),
                    new Run($"Date: {invoice.InvoiceDate:d}\n"),
                    new Run($"Due Date: {invoice.DueDate:d}"),
                }
            });
            headerRow.Cells.Add(invoiceCell);
            headerGroup.Rows.Add(headerRow);
            headerTable.RowGroups.Add(headerGroup);
            document.Blocks.Add(headerTable);

            // ---- Bill To
            document.Blocks.Add(new Paragraph(new Run("BILL TO"))
            {
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 18, 0, 2)
            });
            var customer = invoice.Customer;
            string billTo = customer == null
                ? string.Empty
                : string.Join("\n", new[]
                    {
                        customer.CompanyName,
                        customer.ContactName,
                        customer.Address,
                        string.Join(", ", new[] { customer.City, customer.State, customer.ZipCode }
                            .Where(s => !string.IsNullOrWhiteSpace(s)))
                    }.Where(s => !string.IsNullOrWhiteSpace(s)));
            document.Blocks.Add(new Paragraph(new Run(billTo)) { Margin = new Thickness(0, 0, 0, 14) });

            // ---- Line items table
            var table = new Table { CellSpacing = 0 };
            table.Columns.Add(new TableColumn { Width = new GridLength(5, GridUnitType.Star) });
            table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
            table.Columns.Add(new TableColumn { Width = new GridLength(1.4, GridUnitType.Star) });
            table.Columns.Add(new TableColumn { Width = new GridLength(1.4, GridUnitType.Star) });

            var group = new TableRowGroup();
            var head = new TableRow { Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x3E, 0x50)) };
            foreach (var (text, align) in new[]
                     {
                         ("Description", TextAlignment.Left),
                         ("Qty", TextAlignment.Right),
                         ("Unit Price", TextAlignment.Right),
                         ("Amount", TextAlignment.Right)
                     })
            {
                head.Cells.Add(new TableCell(new Paragraph(new Run(text))
                {
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    TextAlignment = align
                })
                { Padding = new Thickness(6, 4, 6, 4) });
            }
            group.Rows.Add(head);

            bool alternate = false;
            foreach (var line in invoice.InvoiceLines.OrderBy(l => l.LineNumber))
            {
                var row = new TableRow
                {
                    Background = alternate ? new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF7)) : Brushes.White
                };
                alternate = !alternate;

                TableCell Cell(string text, TextAlignment align) =>
                    new(new Paragraph(new Run(text)) { TextAlignment = align })
                    { Padding = new Thickness(6, 3, 6, 3) };

                row.Cells.Add(Cell(line.Description, TextAlignment.Left));
                row.Cells.Add(Cell(line.Quantity.ToString("0.##"), TextAlignment.Right));
                row.Cells.Add(Cell(line.UnitPrice.ToString("C"), TextAlignment.Right));
                row.Cells.Add(Cell(line.Total.ToString("C"), TextAlignment.Right));
                group.Rows.Add(row);
            }
            table.RowGroups.Add(group);
            document.Blocks.Add(table);

            // ---- Totals
            var totals = new Paragraph
            {
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(0, 12, 6, 0)
            };
            totals.Inlines.Add(new Run($"Subtotal: {invoice.SubTotal:C}\n"));
            if (invoice.TaxAmount > 0)
                totals.Inlines.Add(new Run($"Sales Tax ({invoice.TaxRate:0.###}%): {invoice.TaxAmount:C}\n"));
            totals.Inlines.Add(new Run($"Total: {invoice.Total:C}\n") { FontWeight = FontWeights.Bold, FontSize = 14 });
            if (invoice.AmountPaid > 0)
            {
                totals.Inlines.Add(new Run($"Paid: {invoice.AmountPaid:C}\n"));
                totals.Inlines.Add(new Run($"Balance Due: {invoice.Balance:C}")
                { FontWeight = FontWeights.Bold, FontSize = 14 });
            }
            document.Blocks.Add(totals);

            // ---- Notes
            if (!string.IsNullOrWhiteSpace(invoice.Notes))
            {
                document.Blocks.Add(new Paragraph(new Run("Notes"))
                {
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(0, 16, 0, 2)
                });
                document.Blocks.Add(new Paragraph(new Run(invoice.Notes)) { Margin = new Thickness(0) });
            }

            document.Blocks.Add(new Paragraph(new Run("Thank you for your business!"))
            {
                TextAlignment = TextAlignment.Center,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 24, 0, 0)
            });

            return document;
        }
    }
}
