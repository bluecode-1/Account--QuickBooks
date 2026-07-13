using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.ViewModels;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Groups undeposited customer payments into a single bank deposit.
    /// </summary>
    public partial class MakeDepositWindow : Window
    {
        public class PaymentRow : INotifyPropertyChanged
        {
            private bool _isSelected = true;

            public int PaymentId { get; init; }
            public string PaymentNumber { get; init; } = string.Empty;
            public DateTime PaymentDate { get; init; }
            public string CustomerName { get; init; } = string.Empty;
            public PaymentMethod Method { get; init; }
            public decimal Amount { get; init; }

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
        private readonly PostingService _postingService;
        private readonly ObservableCollection<PaymentRow> _rows = new();

        public MakeDepositWindow(AccountingDbContext context, PostingService postingService)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;

            PaymentsGrid.ItemsSource = _rows;
            DepositDatePicker.SelectedDate = DateTime.Today;

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            // Bank accounts = cash-equivalent assets, excluding Undeposited Funds itself
            var bankAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Asset && a.IsActive && a.IsCashEquivalent
                         && a.AccountNumber != PostingService.UndepositedFundsNumber)
                .OrderBy(a => a.AccountNumber)
                .ToListAsync();
            BankAccountCombo.ItemsSource = bankAccounts;
            BankAccountCombo.SelectedValue = bankAccounts
                .FirstOrDefault(a => a.AccountNumber == PostingService.CashNumber)?.Id
                ?? bankAccounts.FirstOrDefault()?.Id;

            var undeposited = await BankingViewModel.GetUndepositedPaymentsAsync(_context);
            foreach (var payment in undeposited)
            {
                var row = new PaymentRow
                {
                    PaymentId = payment.Id,
                    PaymentNumber = payment.PaymentNumber,
                    PaymentDate = payment.PaymentDate,
                    CustomerName = payment.Customer?.CompanyName ?? string.Empty,
                    Method = payment.Method,
                    Amount = payment.Amount
                };
                row.PropertyChanged += (_, _) => UpdateTotal();
                _rows.Add(row);
            }

            UpdateTotal();
        }

        private void UpdateTotal()
        {
            TotalText.Text = _rows.Where(r => r.IsSelected).Sum(r => r.Amount).ToString("C");
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows) row.IsSelected = true;
        }

        private void ClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows) row.IsSelected = false;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            PaymentsGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);

            if (BankAccountCombo.SelectedValue is not int bankAccountId)
            {
                MessageBox.Show("Select the bank account to deposit into.", "Make Deposit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (DepositDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the deposit date.", "Make Deposit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedIds = _rows.Where(r => r.IsSelected).Select(r => r.PaymentId).ToList();
            if (selectedIds.Count == 0)
            {
                MessageBox.Show("Select at least one payment to deposit.", "Make Deposit",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var deposit = await _postingService.CreateDepositAsync(
                    bankAccountId, DepositDatePicker.SelectedDate.Value, MemoBox.Text, selectedIds);

                MessageBox.Show(
                    $"Deposit {deposit.DepositNumber} for {deposit.Total:C} recorded and posted.",
                    "Make Deposit", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Deposit Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
