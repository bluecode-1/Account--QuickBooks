using QuickBooksClone.Core.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace QuickBooksClone.Services
{
    public class CheckData
    {
        public int CheckNumber { get; init; }
        public string Payee { get; init; } = string.Empty;
        public DateTime Date { get; init; }
        public decimal Amount { get; init; }
        public string Memo { get; init; } = string.Empty;
        public List<(string Document, decimal Amount)> StubLines { get; init; } = new();
    }

    public enum CheckFormat
    {
        /// <summary>One check on the top third, two voucher stubs below (QuickBooks-style).</summary>
        Voucher,
        /// <summary>Three checks per page (wallet/standard 3-up stock).</summary>
        ThreePerPage
    }

    /// <summary>
    /// Prints U.S.-format checks onto standard letter check stock using a
    /// FixedDocument (exact positioning). Letter page = 816 x 1056 units at
    /// 96 dpi; each check section is one third = 352 units tall.
    /// </summary>
    public static class CheckPrinter
    {
        private const double PageWidth = 816;
        private const double PageHeight = 1056;
        private const double SectionHeight = PageHeight / 3;

        public static void Print(List<CheckData> checks, CheckFormat format)
        {
            var printDialog = new PrintDialog();
            if (printDialog.ShowDialog() != true) return;

            var document = format == CheckFormat.Voucher
                ? BuildVoucherDocument(checks)
                : BuildThreePerPageDocument(checks);

            printDialog.PrintDocument(document.DocumentPaginator, "Checks");
        }

        private static FixedDocument BuildVoucherDocument(List<CheckData> checks)
        {
            var document = new FixedDocument();

            foreach (var check in checks)
            {
                var page = NewPage();

                // Top third: the check itself
                DrawCheck(page, check, 0);

                // Middle and bottom thirds: voucher stubs (file copy + payee copy)
                DrawStub(page, check, SectionHeight);
                DrawStub(page, check, SectionHeight * 2);

                AddPage(document, page);
            }

            return document;
        }

        private static FixedDocument BuildThreePerPageDocument(List<CheckData> checks)
        {
            var document = new FixedDocument();

            for (int i = 0; i < checks.Count; i += 3)
            {
                var page = NewPage();
                for (int j = 0; j < 3 && i + j < checks.Count; j++)
                    DrawCheck(page, checks[i + j], SectionHeight * j);
                AddPage(document, page);
            }

            return document;
        }

        private static FixedPage NewPage() => new()
        {
            Width = PageWidth,
            Height = PageHeight,
            Background = Brushes.White
        };

        private static void AddPage(FixedDocument document, FixedPage page)
        {
            var pageContent = new PageContent();
            ((System.Windows.Markup.IAddChild)pageContent).AddChild(page);
            document.Pages.Add(pageContent);
        }

        private static void Place(FixedPage page, UIElement element, double left, double top)
        {
            FixedPage.SetLeft(element, left);
            FixedPage.SetTop(element, top);
            page.Children.Add(element);
        }

        private static TextBlock Text(string text, double size = 11,
            FontWeight? weight = null, double width = 0)
        {
            var block = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = size,
                FontWeight = weight ?? FontWeights.Normal
            };
            if (width > 0)
            {
                block.Width = width;
                block.TextTrimming = TextTrimming.CharacterEllipsis;
            }
            return block;
        }

        private static void DrawCheck(FixedPage page, CheckData check, double top)
        {
            const double left = 40;
            const double right = PageWidth - 40;

            // Check number (top right)
            Place(page, Text($"No. {check.CheckNumber}", 13, FontWeights.Bold), right - 120, top + 24);

            // Date
            Place(page, Text("DATE", 8), right - 220, top + 62);
            Place(page, Text(check.Date.ToString("MM/dd/yyyy"), 12), right - 170, top + 58);
            Place(page, new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Width = 170,
                Height = 20
            }, right - 180, top + 58);

            // Payee line + amount box
            Place(page, Text("PAY TO THE\nORDER OF", 8), left, top + 100);
            Place(page, Text(check.Payee, 13, FontWeights.SemiBold, 420), left + 70, top + 106);
            Place(page, new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Width = 440,
                Height = 24
            }, left + 66, top + 104);

            Place(page, new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Width = 150,
                Height = 28,
                Child = new TextBlock
                {
                    Text = check.Amount.ToString("C"),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 6, 0)
                }
            }, right - 150, top + 102);

            // Amount in words
            string words = NumberToWords.MoneyToWords(check.Amount);
            Place(page, Text($"{words} {new string('*', Math.Max(0, 70 - words.Length))}", 11, null, 680), left, top + 152);
            Place(page, new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Width = right - left,
                Height = 20
            }, left, top + 150);
            Place(page, Text("DOLLARS", 8), right - 50, top + 156);

            // Memo + signature line
            Place(page, Text("MEMO", 8), left, top + 262);
            Place(page, Text(check.Memo, 10, null, 300), left + 44, top + 258);
            Place(page, new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Width = 300,
                Height = 20
            }, left + 40, top + 258);

            Place(page, new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Width = 260,
                Height = 20
            }, right - 260, top + 258);
            Place(page, Text("AUTHORIZED SIGNATURE", 7), right - 200, top + 282);
        }

        private static void DrawStub(FixedPage page, CheckData check, double top)
        {
            const double left = 40;

            Place(page, new Border
            {
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Width = PageWidth - 80,
                Height = 1
            }, left, top + 4);

            Place(page, Text($"Check No. {check.CheckNumber}", 11, FontWeights.Bold), left, top + 20);
            Place(page, Text(check.Date.ToString("MM/dd/yyyy"), 11), left + 200, top + 20);
            Place(page, Text(check.Payee, 11, FontWeights.SemiBold, 320), left + 320, top + 20);
            Place(page, Text(check.Amount.ToString("C"), 11, FontWeights.Bold), PageWidth - 160, top + 20);

            double y = top + 56;
            Place(page, Text("Bill / Reference", 9, FontWeights.Bold), left, y);
            Place(page, Text("Amount", 9, FontWeights.Bold), PageWidth - 160, y);
            y += 20;

            foreach (var (documentNumber, amount) in check.StubLines.Take(8))
            {
                Place(page, Text(documentNumber, 10, null, 500), left, y);
                Place(page, Text(amount.ToString("C"), 10), PageWidth - 160, y);
                y += 18;
            }

            if (check.StubLines.Count > 8)
                Place(page, Text($"... and {check.StubLines.Count - 8} more", 9), left, y);
        }
    }
}
