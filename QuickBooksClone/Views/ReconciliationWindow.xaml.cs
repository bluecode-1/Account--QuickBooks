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
using System.Windows.Media;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Bank reconciliation: check off ledger transactions that appear on the
    /// bank statement until the cleared balance matches the statement's
    /// ending balance, then finish to lock in the cleared status.
    /// </summary>
    public partial class ReconciliationWindow : Window
    {
        public class LineRow : INotifyPropertyChanged
        {
            private bool _isSelected;

            public int LineId { get; init; }
            public DateTime Date { get; init; }
            public string JournalNumber { get; init; } = string.Empty;
            public string Description { get; init; } = string.Empty;
            public decimal? Deposit { get; init; }    // debit to the bank account
            public decimal? Payment { get; init; }    // credit to the bank account
            public decimal Delta => (Deposit ?? 0) - (Payment ?? 0);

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
        private readonly BankingService _bankingService;
        private readonly ObservableCollection<LineRow> _rows = new();
        private decimal _previouslyCleared;

        public ReconciliationWindow(AccountingDbContext context, BankingService bankingService)
        {
            InitializeComponent();
            _context = context;
            _bankingService = bankingService;

            LinesGrid.ItemsSource = _rows;
            StatementDatePicker.SelectedDate = DateTime.Today;

            Loaded += async (_, _) =>
            {
                var bankAccounts = await _context.Accounts
                    .Where(a => a.Type == AccountType.Asset && a.IsActive && a.IsCashEquivalent)
                    .OrderBy(a => a.AccountNumber)
                    .ToListAsync();
                AccountCombo.ItemsSource = bankAccounts;
                if (bankAccounts.Count > 0)
                    AccountCombo.SelectedIndex = 0;
            };
        }

        private async void Load_Click(object sender, RoutedEventArgs e)
        {
            if (AccountCombo.SelectedValue is not int accountId)
            {
                MessageBox.Show("Select the bank account to reconcile.", "Reconcile",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (StatementDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the statement ending date.", "Reconcile",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _rows.Clear();

                _previouslyCleared = await _bankingService.GetClearedBalanceAsync(accountId);

                var lines = await _bankingService.GetUnclearedLinesAsync(
                    accountId, StatementDatePicker.SelectedDate.Value);

                foreach (var line in lines)
                {
                    var row = new LineRow
                    {
                        LineId = line.Id,
                        Date = line.JournalEntry.EntryDate,
                        JournalNumber = line.JournalEntry.JournalNumber,
                        Description = string.IsNullOrWhiteSpace(line.Description)
                            ? line.JournalEntry.Description
                            : line.Description,
                        Deposit = line.DebitAmount != 0 ? line.DebitAmount : null,
                        Payment = line.CreditAmount != 0 ? line.CreditAmount : null
                    };
                    row.PropertyChanged += (_, _) => UpdateMath();
                    _rows.Add(row);
                }

                UpdateMath();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Reconcile", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AccountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _rows.Clear();
            UpdateMath();
        }

        private void StatementDate_Changed(object sender, RoutedEventArgs e)
        {
            if (IsLoaded) UpdateMath();
        }

        private void EndingBalance_Changed(object sender, TextChangedEventArgs e)
        {
            if (IsLoaded) UpdateMath();
        }

        private decimal StatementEndingBalance()
            => decimal.TryParse(EndingBalanceBox.Text, out decimal balance) ? balance : 0;

        private void UpdateMath()
        {
            decimal sessionCleared = _rows.Where(r => r.IsSelected).Sum(r => r.Delta);
            decimal clearedBalance = _previouslyCleared + sessionCleared;
            decimal difference = StatementEndingBalance() - clearedBalance;

            PreviouslyClearedText.Text = _previouslyCleared.ToString("C");
            SessionClearedText.Text = sessionCleared.ToString("C");
            ClearedBalanceText.Text = clearedBalance.ToString("C");
            DifferenceText.Text = difference.ToString("C");

            bool balanced = Math.Abs(difference) < 0.005m && _rows.Any(r => r.IsSelected);
            DifferenceText.Foreground = Math.Abs(difference) < 0.005m ? Brushes.Green : Brushes.Red;
            FinishButton.IsEnabled = balanced;
        }

        private async void Finish_Click(object sender, RoutedEventArgs e)
        {
            LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (AccountCombo.SelectedValue is not int accountId ||
                StatementDatePicker.SelectedDate == null)
                return;

            var selectedIds = _rows.Where(r => r.IsSelected).Select(r => r.LineId).ToList();
            if (selectedIds.Count == 0) return;

            try
            {
                var reconciliation = await _bankingService.CompleteReconciliationAsync(
                    accountId,
                    StatementDatePicker.SelectedDate.Value,
                    StatementEndingBalance(),
                    selectedIds);

                MessageBox.Show(
                    $"Reconciliation complete!\n\n" +
                    $"{selectedIds.Count} transaction(s) cleared.\n" +
                    $"Statement date: {reconciliation.StatementDate:d}\n" +
                    $"Cleared balance: {reconciliation.ClearedBalance:C}",
                    "Reconciled", MessageBoxButton.OK, MessageBoxImage.Information);

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Reconcile Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
