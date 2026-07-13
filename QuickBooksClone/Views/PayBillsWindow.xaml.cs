using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Pay Bills workflow: select open bills (any vendor), choose the payment
    /// account, and record the payments. One payment is created per vendor.
    /// </summary>
    public partial class PayBillsWindow : Window
    {
        public class OpenBillRow : INotifyPropertyChanged
        {
            private bool _isSelected;
            private decimal _amountToPay;

            public int BillId { get; init; }
            public int VendorId { get; init; }
            public string BillNumber { get; init; } = string.Empty;
            public string VendorName { get; init; } = string.Empty;
            public DateTime DueDate { get; init; }
            public decimal Total { get; init; }
            public decimal Balance { get; init; }

            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    _isSelected = value;
                    if (value && _amountToPay == 0)
                        _amountToPay = Balance;
                    if (!value)
                        _amountToPay = 0;
                    Notify(nameof(IsSelected));
                    Notify(nameof(AmountToPay));
                }
            }

            public decimal AmountToPay
            {
                get => _amountToPay;
                set
                {
                    _amountToPay = value;
                    _isSelected = value > 0;
                    Notify(nameof(AmountToPay));
                    Notify(nameof(IsSelected));
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
            private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly ObservableCollection<OpenBillRow> _rows = new();

        public PayBillsWindow(AccountingDbContext context, PostingService postingService)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;

            BillsGrid.ItemsSource = _rows;
            MethodCombo.ItemsSource = Enum.GetValues(typeof(PaymentMethod));
            MethodCombo.SelectedIndex = 1; // Check
            PaymentDatePicker.SelectedDate = DateTime.Today;

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            var assetAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Asset && a.IsActive)
                .OrderBy(a => a.AccountNumber)
                .ToListAsync();
            PaymentAccountCombo.ItemsSource = assetAccounts;
            PaymentAccountCombo.SelectedValue = assetAccounts
                .FirstOrDefault(a => a.AccountNumber == PostingService.CashNumber)?.Id;

            var openBills = await _context.Bills
                .Include(b => b.BillLines)
                .Include(b => b.Vendor)
                .Where(b => b.Status != BillStatus.Draft
                         && b.Status != BillStatus.Void
                         && b.Status != BillStatus.Paid)
                .OrderBy(b => b.DueDate)
                .ToListAsync();

            foreach (var bill in openBills.Where(b => b.Balance > 0))
            {
                var row = new OpenBillRow
                {
                    BillId = bill.Id,
                    VendorId = bill.VendorId,
                    BillNumber = bill.BillNumber,
                    VendorName = bill.Vendor.CompanyName,
                    DueDate = bill.DueDate,
                    Total = bill.Total,
                    Balance = bill.Balance
                };
                row.PropertyChanged += (_, _) => UpdateTotal();
                _rows.Add(row);
            }
        }

        private void BillsGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateTotal), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void UpdateTotal()
        {
            TotalPaymentText.Text = _rows.Where(r => r.IsSelected).Sum(r => r.AmountToPay).ToString("C");
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows)
                row.IsSelected = true;
        }

        private void ClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows)
                row.IsSelected = false;
        }

        private async void Pay_Click(object sender, RoutedEventArgs e)
        {
            BillsGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (PaymentAccountCombo.SelectedValue is not int paymentAccountId)
            {
                MessageBox.Show("Select the payment account.", "Pay Bills", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (PaymentDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the payment date.", "Pay Bills", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selected = _rows.Where(r => r.IsSelected && r.AmountToPay > 0).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Select at least one bill to pay.", "Pay Bills", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var overPaid = selected.FirstOrDefault(r => r.AmountToPay - r.Balance > 0.005m);
            if (overPaid != null)
            {
                MessageBox.Show(
                    $"Amount to pay on bill {overPaid.BillNumber} exceeds its open balance.",
                    "Pay Bills", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // One payment (one check) per vendor
                var byVendor = selected.GroupBy(r => r.VendorId).ToList();
                var paymentNumbers = new System.Collections.Generic.List<string>();

                foreach (var vendorGroup in byVendor)
                {
                    var payment = await _postingService.PayVendorBillsAsync(
                        vendorGroup.Key,
                        PaymentDatePicker.SelectedDate.Value,
                        (PaymentMethod)(MethodCombo.SelectedItem ?? PaymentMethod.Check),
                        paymentAccountId,
                        ReferenceBox.Text,
                        vendorGroup.Select(r => (r.BillId, r.AmountToPay)).ToList());

                    paymentNumbers.Add($"{payment.PaymentNumber} ({payment.Amount:C})");
                }

                MessageBox.Show(
                    $"Recorded and posted {paymentNumbers.Count} payment(s):\n{string.Join("\n", paymentNumbers)}",
                    "Pay Bills", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Payment Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
