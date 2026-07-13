using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Prints vendor payment checks on standard U.S. check stock:
    /// voucher (check + 2 stubs) or 3-per-page. Assigns check numbers
    /// to payments after printing.
    /// </summary>
    public partial class PrintChecksWindow : Window
    {
        public class CheckRow : INotifyPropertyChanged
        {
            private bool _isSelected = true;

            public int PaymentId { get; init; }
            public string PaymentNumber { get; init; } = string.Empty;
            public DateTime Date { get; init; }
            public string Payee { get; init; } = string.Empty;
            public string Memo { get; init; } = string.Empty;
            public decimal Amount { get; init; }
            public List<(string Document, decimal Amount)> StubLines { get; init; } = new();

            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
        }

        private readonly AccountingDbContext _context;
        private readonly ObservableCollection<CheckRow> _rows = new();

        public PrintChecksWindow(AccountingDbContext context)
        {
            InitializeComponent();
            _context = context;

            ChecksGrid.ItemsSource = _rows;
            FormatCombo.ItemsSource = Enum.GetValues(typeof(CheckFormat));
            FormatCombo.SelectedIndex = 0;

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            // Vendor check payments that have not been printed yet
            var payments = await _context.Payments
                .Include(p => p.Vendor)
                .Include(p => p.Applications).ThenInclude(a => a.Bill)
                .Where(p => p.Type == PaymentType.VendorPayment
                         && !p.IsVoided
                         && p.Method == PaymentMethod.Check
                         && p.CheckNumber == "")
                .OrderBy(p => p.PaymentDate)
                .ToListAsync();

            foreach (var payment in payments)
            {
                _rows.Add(new CheckRow
                {
                    PaymentId = payment.Id,
                    PaymentNumber = payment.PaymentNumber,
                    Date = payment.PaymentDate,
                    Payee = payment.Vendor?.CompanyName ?? string.Empty,
                    Memo = payment.ReferenceNumber,
                    Amount = payment.Amount,
                    StubLines = payment.Applications
                        .Where(a => a.Bill != null)
                        .Select(a => ($"Bill {a.Bill!.BillNumber}", a.Amount))
                        .ToList()
                });
            }

            // Suggest the next check number from history
            var lastNumbers = await _context.Payments
                .Where(p => p.CheckNumber != "")
                .Select(p => p.CheckNumber)
                .ToListAsync();
            int highest = lastNumbers
                .Select(n => int.TryParse(n, out int value) ? value : 0)
                .DefaultIfEmpty(1000)
                .Max();
            StartNumberBox.Text = (highest + 1).ToString();

            SummaryText.Text = $"{_rows.Count} unprinted check payment(s)";
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows) row.IsSelected = true;
        }

        private void ClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows) row.IsSelected = false;
        }

        private async void Print_Click(object sender, RoutedEventArgs e)
        {
            ChecksGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (!int.TryParse(StartNumberBox.Text, out int startNumber) || startNumber <= 0)
            {
                MessageBox.Show("Enter a valid starting check number.", "Print Checks",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selected = _rows.Where(r => r.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Select at least one check to print.", "Print Checks",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var format = (CheckFormat)(FormatCombo.SelectedItem ?? CheckFormat.Voucher);

            var checks = selected.Select((row, index) => new CheckData
            {
                CheckNumber = startNumber + index,
                Payee = row.Payee,
                Date = row.Date,
                Amount = row.Amount,
                Memo = row.Memo,
                StubLines = row.StubLines
            }).ToList();

            try
            {
                CheckPrinter.Print(checks, format);

                var confirm = MessageBox.Show(
                    "Did the checks print correctly?\n\n" +
                    "Choosing Yes assigns the check numbers to these payments.",
                    "Print Checks", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (confirm == MessageBoxResult.Yes)
                {
                    for (int i = 0; i < selected.Count; i++)
                    {
                        var payment = await _context.Payments.FirstAsync(p => p.Id == selected[i].PaymentId);
                        payment.CheckNumber = (startNumber + i).ToString();
                        payment.ModifiedDate = DateTime.Now;
                    }
                    await _context.SaveChangesAsync();

                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Print Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
