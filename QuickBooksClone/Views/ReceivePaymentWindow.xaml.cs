using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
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
    /// Receive a customer payment and apply it across one or more open invoices.
    /// Supports partial payments and multiple invoices per payment.
    /// </summary>
    public partial class ReceivePaymentWindow : Window
    {
        public class OpenInvoiceRow : INotifyPropertyChanged
        {
            private decimal _amountToApply;

            public int InvoiceId { get; init; }
            public string InvoiceNumber { get; init; } = string.Empty;
            public DateTime InvoiceDate { get; init; }
            public DateTime DueDate { get; init; }
            public decimal Total { get; init; }
            public decimal Balance { get; init; }

            public decimal AmountToApply
            {
                get => _amountToApply;
                set
                {
                    _amountToApply = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AmountToApply)));
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
        }

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly int? _preselectedCustomerId;
        private readonly ObservableCollection<OpenInvoiceRow> _rows = new();

        public ReceivePaymentWindow(AccountingDbContext context, PostingService postingService, int? preselectedCustomerId = null)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;
            _preselectedCustomerId = preselectedCustomerId;

            InvoicesGrid.ItemsSource = _rows;
            MethodCombo.ItemsSource = Enum.GetValues(typeof(PaymentMethod));
            MethodCombo.SelectedIndex = 1; // Check
            PaymentDatePicker.SelectedDate = DateTime.Today;

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            var customers = await _context.Customers
                .Where(c => c.IsActive)
                .OrderBy(c => c.CompanyName)
                .ToListAsync();
            CustomerCombo.ItemsSource = customers;

            var assetAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Asset && a.IsActive)
                .OrderBy(a => a.AccountNumber)
                .ToListAsync();
            DepositToCombo.ItemsSource = assetAccounts;

            // Default to Undeposited Funds (QuickBooks-style): payments are held
            // there until grouped into a bank deposit on the Banking screen.
            DepositToCombo.SelectedValue =
                (assetAccounts.FirstOrDefault(a => a.AccountNumber == PostingService.UndepositedFundsNumber)
                 ?? assetAccounts.FirstOrDefault(a => a.AccountNumber == PostingService.CashNumber))?.Id;

            if (_preselectedCustomerId.HasValue)
                CustomerCombo.SelectedValue = _preselectedCustomerId.Value;
        }

        private async void CustomerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _rows.Clear();
            UpdateTotalApplied();

            if (CustomerCombo.SelectedValue is not int customerId)
                return;

            var openInvoices = await _context.Invoices
                .Include(i => i.InvoiceLines)
                .Where(i => i.CustomerId == customerId
                         && i.Status != InvoiceStatus.Draft
                         && i.Status != InvoiceStatus.Void
                         && i.Status != InvoiceStatus.Paid)
                .OrderBy(i => i.DueDate)
                .ToListAsync();

            foreach (var invoice in openInvoices.Where(i => i.Balance > 0))
            {
                var row = new OpenInvoiceRow
                {
                    InvoiceId = invoice.Id,
                    InvoiceNumber = invoice.InvoiceNumber,
                    InvoiceDate = invoice.InvoiceDate,
                    DueDate = invoice.DueDate,
                    Total = invoice.Total,
                    Balance = invoice.Balance
                };
                row.PropertyChanged += (_, _) => UpdateTotalApplied();
                _rows.Add(row);
            }
        }

        private void InvoicesGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateTotalApplied), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void UpdateTotalApplied()
        {
            TotalAppliedText.Text = _rows.Sum(r => r.AmountToApply).ToString("C");
        }

        /// <summary>Distributes the received amount across open invoices, oldest due date first.</summary>
        private void AutoApply_Click(object sender, RoutedEventArgs e)
        {
            if (!decimal.TryParse(AmountReceivedBox.Text, out var remaining) || remaining <= 0)
            {
                MessageBox.Show("Enter the amount received first.", "Receive Payment",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            foreach (var row in _rows)
            {
                var applied = Math.Min(remaining, row.Balance);
                row.AmountToApply = applied;
                remaining -= applied;
            }

            if (remaining > 0.005m)
            {
                MessageBox.Show(
                    $"{remaining:C} could not be applied - it exceeds the customer's total open balance.",
                    "Receive Payment", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            InvoicesGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (CustomerCombo.SelectedValue is not int customerId)
            {
                MessageBox.Show("Select a customer.", "Receive Payment", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (DepositToCombo.SelectedValue is not int depositToAccountId)
            {
                MessageBox.Show("Select the account to deposit to.", "Receive Payment", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (PaymentDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the payment date.", "Receive Payment", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var applications = _rows
                .Where(r => r.AmountToApply > 0)
                .Select(r => (r.InvoiceId, r.AmountToApply))
                .ToList();

            if (applications.Count == 0)
            {
                MessageBox.Show("Enter an amount to apply to at least one invoice.", "Receive Payment",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var overApplied = _rows.FirstOrDefault(r => r.AmountToApply - r.Balance > 0.005m);
            if (overApplied != null)
            {
                MessageBox.Show(
                    $"Amount applied to invoice {overApplied.InvoiceNumber} exceeds its open balance.",
                    "Receive Payment", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var payment = await _postingService.ReceiveCustomerPaymentAsync(
                    customerId,
                    PaymentDatePicker.SelectedDate.Value,
                    (PaymentMethod)(MethodCombo.SelectedItem ?? PaymentMethod.Check),
                    depositToAccountId,
                    ReferenceBox.Text,
                    applications);

                MessageBox.Show(
                    $"Payment {payment.PaymentNumber} for {payment.Amount:C} recorded and posted.",
                    "Receive Payment", MessageBoxButton.OK, MessageBoxImage.Information);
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
