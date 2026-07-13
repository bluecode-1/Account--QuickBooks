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
    /// Editor for manual journal entries with debit/credit lines and
    /// balance validation before posting.
    /// </summary>
    public partial class JournalEntryEditorWindow : Window
    {
        public class AccountChoice
        {
            public int Id { get; init; }
            public string FullDisplayName { get; init; } = string.Empty;
        }

        public class LineRow : INotifyPropertyChanged
        {
            private int? _accountId;
            private string _description = string.Empty;
            private decimal _debit;
            private decimal _credit;

            public int? AccountId
            {
                get => _accountId;
                set { _accountId = value; Notify(nameof(AccountId)); }
            }

            public string Description
            {
                get => _description;
                set { _description = value; Notify(nameof(Description)); }
            }

            public decimal Debit
            {
                get => _debit;
                set
                {
                    _debit = value;
                    if (value > 0) _credit = 0;
                    Notify(nameof(Debit));
                    Notify(nameof(Credit));
                }
            }

            public decimal Credit
            {
                get => _credit;
                set
                {
                    _credit = value;
                    if (value > 0) _debit = 0;
                    Notify(nameof(Credit));
                    Notify(nameof(Debit));
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
            private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly JournalEntry? _existing;
        private readonly ObservableCollection<LineRow> _lines = new();

        public JournalEntryEditorWindow(AccountingDbContext context, PostingService postingService, JournalEntry? existing = null)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;
            _existing = existing;

            LinesGrid.ItemsSource = _lines;
            _lines.CollectionChanged += (_, _) => UpdateBalanceIndicator();

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            var accounts = await _context.Accounts
                .Where(a => a.IsActive)
                .OrderBy(a => a.AccountNumber)
                .Select(a => new AccountChoice
                {
                    Id = a.Id,
                    FullDisplayName = a.AccountNumber + " - " + a.Name
                })
                .ToListAsync();
            LineAccountColumn.ItemsSource = accounts;

            if (_existing != null)
            {
                TitleText.Text = $"Edit Journal Entry {_existing.JournalNumber}";
                EntryDatePicker.SelectedDate = _existing.EntryDate;
                DescriptionBox.Text = _existing.Description;
                ReferenceBox.Text = _existing.Reference;

                foreach (var line in _existing.JournalEntryLines.OrderBy(l => l.LineNumber))
                {
                    var row = new LineRow
                    {
                        AccountId = line.AccountId,
                        Description = line.Description,
                        Debit = line.DebitAmount,
                        Credit = line.CreditAmount
                    };
                    row.PropertyChanged += (_, _) => UpdateBalanceIndicator();
                    _lines.Add(row);
                }
            }
            else
            {
                EntryDatePicker.SelectedDate = DateTime.Today;
                AddNewLine();
                AddNewLine();
            }

            UpdateBalanceIndicator();
        }

        private void AddNewLine()
        {
            var row = new LineRow();
            row.PropertyChanged += (_, _) => UpdateBalanceIndicator();
            _lines.Add(row);
        }

        private void AddLine_Click(object sender, RoutedEventArgs e) => AddNewLine();

        private void RemoveLine_Click(object sender, RoutedEventArgs e)
        {
            if (LinesGrid.SelectedItem is LineRow row)
                _lines.Remove(row);
        }

        private void LinesGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateBalanceIndicator), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void UpdateBalanceIndicator()
        {
            decimal debits = _lines.Sum(l => l.Debit);
            decimal credits = _lines.Sum(l => l.Credit);
            TotalDebitsText.Text = debits.ToString("C");
            TotalCreditsText.Text = credits.ToString("C");

            bool balanced = Math.Abs(debits - credits) < 0.01m && debits > 0;
            BalanceStatusText.Text = balanced
                ? "✓ Entry is balanced"
                : $"✗ Out of balance by {Math.Abs(debits - credits):C}";
            BalanceStatusText.Foreground = balanced ? Brushes.Green : Brushes.Red;
        }

        private bool Validate()
        {
            LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (string.IsNullOrWhiteSpace(DescriptionBox.Text))
            {
                MessageBox.Show("Enter a description.", "Journal Entry", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (EntryDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the entry date.", "Journal Entry", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            var effective = _lines.Where(l => l.Debit != 0 || l.Credit != 0).ToList();
            if (effective.Count < 2)
            {
                MessageBox.Show("A journal entry needs at least two lines with amounts.",
                    "Journal Entry", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (effective.Any(l => l.AccountId == null))
            {
                MessageBox.Show("Every line with an amount must have an account selected.",
                    "Journal Entry", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            return true;
        }

        private void ApplyToEntry(JournalEntry entry)
        {
            entry.EntryDate = EntryDatePicker.SelectedDate!.Value;
            entry.Description = DescriptionBox.Text.Trim();
            entry.Reference = ReferenceBox.Text;
            entry.ModifiedDate = DateTime.Now;

            entry.JournalEntryLines.Clear();
            int lineNo = 1;
            foreach (var row in _lines.Where(l => l.Debit != 0 || l.Credit != 0))
            {
                entry.JournalEntryLines.Add(new JournalEntryLine
                {
                    LineNumber = lineNo++,
                    AccountId = row.AccountId!.Value,
                    Description = row.Description,
                    DebitAmount = row.Debit,
                    CreditAmount = row.Credit
                });
            }
        }

        private async void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            if (!Validate()) return;

            try
            {
                var entry = _existing ?? new JournalEntry();
                ApplyToEntry(entry);

                if (string.IsNullOrWhiteSpace(entry.JournalNumber))
                    entry.JournalNumber = await _postingService.NextJournalNumberAsync();
                if (entry.Id == 0)
                    _context.JournalEntries.Add(entry);

                await _context.SaveChangesAsync();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void Post_Click(object sender, RoutedEventArgs e)
        {
            if (!Validate()) return;

            try
            {
                var entry = _existing ?? new JournalEntry();
                ApplyToEntry(entry);
                await _postingService.PostManualEntryAsync(entry);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Post Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
