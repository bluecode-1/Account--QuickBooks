using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Imports OFX/QFX/CSV bank files: matched transactions clear their
    /// ledger lines; unmatched ones can be categorized and posted.
    /// </summary>
    public partial class BankImportWindow : Window
    {
        public class ImportRow : INotifyPropertyChanged
        {
            private bool _apply;
            private int? _categoryAccountId;

            public DateTime Date { get; init; }
            public string Description { get; init; } = string.Empty;
            public decimal Amount { get; init; }
            public int? MatchedLineId { get; init; }
            public string MatchDescription { get; init; } = string.Empty;

            public bool Apply
            {
                get => _apply;
                set { _apply = value; Notify(nameof(Apply)); }
            }

            public int? CategoryAccountId
            {
                get => _categoryAccountId;
                set { _categoryAccountId = value; Notify(nameof(CategoryAccountId)); }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
            private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly BankingService _bankingService;
        private readonly ObservableCollection<ImportRow> _rows = new();

        public BankImportWindow(AccountingDbContext context, PostingService postingService, BankingService bankingService)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;
            _bankingService = bankingService;

            TransactionsGrid.ItemsSource = _rows;

            Loaded += async (_, _) =>
            {
                var bankAccounts = await _context.Accounts
                    .Where(a => a.Type == AccountType.Asset && a.IsActive && a.IsCashEquivalent)
                    .OrderBy(a => a.AccountNumber)
                    .ToListAsync();
                AccountCombo.ItemsSource = bankAccounts;
                if (bankAccounts.Count > 0)
                    AccountCombo.SelectedIndex = 0;

                // Category accounts for unmatched transactions
                var categories = await _context.Accounts
                    .Where(a => (a.Type == AccountType.Revenue || a.Type == AccountType.Expense) && a.IsActive)
                    .OrderBy(a => a.AccountNumber)
                    .ToListAsync();
                CategoryColumn.ItemsSource = categories;
            };
        }

        private async void OpenFile_Click(object sender, RoutedEventArgs e)
        {
            if (AccountCombo.SelectedValue is not int accountId)
            {
                MessageBox.Show("Select the bank account first.", "Import",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dialog = new OpenFileDialog
            {
                Filter = "Bank files (*.ofx;*.qfx;*.csv)|*.ofx;*.qfx;*.csv|All files (*.*)|*.*"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                var transactions = BankingService.ParseBankFile(dialog.FileName);
                if (transactions.Count == 0)
                {
                    MessageBox.Show("No transactions were found in the file.", "Import",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var matches = await _bankingService.MatchTransactionsAsync(accountId, transactions);

                _rows.Clear();
                foreach (var match in matches)
                {
                    _rows.Add(new ImportRow
                    {
                        Date = match.Transaction.Date,
                        Description = match.Transaction.Description,
                        Amount = match.Transaction.Amount,
                        MatchedLineId = match.MatchedLine?.Id,
                        MatchDescription = match.MatchDescription,
                        Apply = match.MatchedLine != null
                    });
                }

                FileNameText.Text = Path.GetFileName(dialog.FileName);
                int matched = matches.Count(m => m.MatchedLine != null);
                SummaryText.Text = $"{matches.Count} transactions: {matched} matched, {matches.Count - matched} unmatched";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Import Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void Apply_Click(object sender, RoutedEventArgs e)
        {
            TransactionsGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (AccountCombo.SelectedValue is not int accountId) return;

            var toApply = _rows.Where(r => r.Apply).ToList();
            if (toApply.Count == 0)
            {
                MessageBox.Show("Check 'Apply' on at least one row.", "Import",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var unmatchedWithoutCategory = toApply
                .Where(r => r.MatchedLineId == null && r.CategoryAccountId == null)
                .ToList();
            if (unmatchedWithoutCategory.Count > 0)
            {
                MessageBox.Show(
                    $"{unmatchedWithoutCategory.Count} unmatched row(s) have no category account selected. " +
                    "Pick a category for them or uncheck 'Apply'.",
                    "Import", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                int cleared = 0, created = 0;

                foreach (var row in toApply)
                {
                    if (row.MatchedLineId.HasValue)
                    {
                        // Matched: mark the ledger line cleared
                        var line = await _context.JournalEntryLines
                            .FirstAsync(l => l.Id == row.MatchedLineId.Value);
                        if (!line.IsCleared)
                        {
                            line.IsCleared = true;
                            line.ClearedDate = row.Date;
                            cleared++;
                        }
                    }
                    else
                    {
                        // Unmatched: create and post a categorized entry, pre-cleared
                        var entry = new JournalEntry
                        {
                            JournalNumber = await _postingService.NextJournalNumberAsync(),
                            EntryDate = row.Date,
                            Description = string.IsNullOrWhiteSpace(row.Description)
                                ? "Imported bank transaction"
                                : row.Description,
                            SourceType = JournalSourceType.Manual,
                            IsPosted = true,
                            PostedDate = DateTime.Now
                        };

                        decimal amount = Math.Abs(row.Amount);
                        var bankLine = new JournalEntryLine
                        {
                            LineNumber = 1,
                            AccountId = accountId,
                            Description = row.Description,
                            IsCleared = true,
                            ClearedDate = row.Date
                        };
                        var categoryLine = new JournalEntryLine
                        {
                            LineNumber = 2,
                            AccountId = row.CategoryAccountId!.Value,
                            Description = row.Description
                        };

                        if (row.Amount > 0)
                        {
                            bankLine.DebitAmount = amount;      // money in
                            categoryLine.CreditAmount = amount;
                        }
                        else
                        {
                            bankLine.CreditAmount = amount;     // money out
                            categoryLine.DebitAmount = amount;
                        }

                        entry.JournalEntryLines.Add(bankLine);
                        entry.JournalEntryLines.Add(categoryLine);
                        _context.JournalEntries.Add(entry);
                        await _context.SaveChangesAsync();
                        created++;
                    }
                }

                await _context.SaveChangesAsync();
                await _postingService.RecalculateBalancesAsync();

                MessageBox.Show(
                    $"Import applied.\n\nCleared existing transactions: {cleared}\nNew entries created: {created}",
                    "Import Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Import Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
