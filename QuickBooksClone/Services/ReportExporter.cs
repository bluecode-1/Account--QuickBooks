using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace QuickBooksClone.Services
{
    /// <summary>
    /// Exports report data to CSV (opens in Excel) or prints it - choosing the
    /// "Microsoft Print to PDF" printer in the print dialog produces a PDF.
    /// </summary>
    public static class ReportExporter
    {
        private static string FormatValue(object? value) => value switch
        {
            null => string.Empty,
            decimal d => d.ToString("C"),
            DateTime dt => dt.ToString("d"),
            bool b => b ? "Yes" : "No",
            _ => value.ToString() ?? string.Empty
        };

        private static string CsvField(object? value)
        {
            string text = value switch
            {
                null => string.Empty,
                decimal d => d.ToString("0.00"),
                DateTime dt => dt.ToString("yyyy-MM-dd"),
                bool b => b ? "Yes" : "No",
                _ => value.ToString() ?? string.Empty
            };

            if (text.Contains(',') || text.Contains('"') || text.Contains('\n'))
                text = $"\"{text.Replace("\"", "\"\"")}\"";
            return text;
        }

        public static void ExportCsv(string defaultFileName, string[] headers, IEnumerable<object?[]> rows)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                FileName = defaultFileName,
                DefaultExt = ".csv"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine(string.Join(",", headers.Select(h => CsvField(h))));
                foreach (var row in rows)
                    sb.AppendLine(string.Join(",", row.Select(CsvField)));

                // UTF-8 with BOM so Excel detects the encoding
                File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));

                MessageBox.Show($"Exported to:\n{dialog.FileName}", "Export Complete",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Export Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public static void Print(string title, string subtitle, string[] headers, IEnumerable<object?[]> rows)
        {
            try
            {
                var printDialog = new PrintDialog();
                if (printDialog.ShowDialog() != true) return;

                var document = BuildDocument(title, subtitle, headers, rows.ToList());
                document.PageWidth = printDialog.PrintableAreaWidth;
                document.PageHeight = printDialog.PrintableAreaHeight;
                document.ColumnWidth = printDialog.PrintableAreaWidth;
                document.PagePadding = new Thickness(40);

                printDialog.PrintDocument(
                    ((IDocumentPaginatorSource)document).DocumentPaginator, title);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Print Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static FlowDocument BuildDocument(string title, string subtitle,
            string[] headers, List<object?[]> rows)
        {
            var document = new FlowDocument
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10
            };

            document.Blocks.Add(new Paragraph(new Run(title))
            {
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 2)
            });
            document.Blocks.Add(new Paragraph(new Run(subtitle))
            {
                FontSize = 10,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var table = new Table { CellSpacing = 0 };
            foreach (var _ in headers)
                table.Columns.Add(new TableColumn());

            var headerGroup = new TableRowGroup();
            var headerRow = new TableRow { Background = Brushes.LightGray };
            foreach (var header in headers)
            {
                headerRow.Cells.Add(new TableCell(new Paragraph(new Run(header))
                {
                    FontWeight = FontWeights.Bold
                })
                {
                    Padding = new Thickness(4),
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(0, 0, 0, 1)
                });
            }
            headerGroup.Rows.Add(headerRow);
            table.RowGroups.Add(headerGroup);

            var bodyGroup = new TableRowGroup();
            foreach (var row in rows)
            {
                var tableRow = new TableRow();
                foreach (var cell in row)
                {
                    var paragraph = new Paragraph(new Run(FormatValue(cell)));
                    if (cell is decimal)
                        paragraph.TextAlignment = TextAlignment.Right;

                    tableRow.Cells.Add(new TableCell(paragraph)
                    {
                        Padding = new Thickness(4, 2, 4, 2),
                        BorderBrush = Brushes.LightGray,
                        BorderThickness = new Thickness(0, 0, 0, 0.5)
                    });
                }
                bodyGroup.Rows.Add(tableRow);
            }
            table.RowGroups.Add(bodyGroup);

            document.Blocks.Add(table);
            return document;
        }
    }
}
