using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class JournalEntriesViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private ObservableCollection<JournalEntry> _journalEntries = new();
        private System.Collections.Generic.List<JournalEntry> _allEntries = new();
        private JournalEntry? _selectedEntry;
        private string _filterText = string.Empty;

        public JournalEntriesViewModel(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;

            NewEntryCommand = new RelayCommand(_ => NewEntry());
            EditEntryCommand = new RelayCommand(_ => EditEntry(),
                _ => SelectedEntry is { IsPosted: false, SourceType: JournalSourceType.Manual });
            PostEntryCommand = new AsyncRelayCommand(async _ => await PostEntryAsync(),
                _ => SelectedEntry is { IsPosted: false, SourceType: JournalSourceType.Manual });
            VoidEntryCommand = new AsyncRelayCommand(async _ => await VoidEntryAsync(),
                _ => SelectedEntry is { IsPosted: true, IsReversed: false, SourceType: JournalSourceType.Manual });
            DeleteDraftCommand = new AsyncRelayCommand(async _ => await DeleteDraftAsync(),
                _ => SelectedEntry is { IsPosted: false, SourceType: JournalSourceType.Manual });
            CloseBooksCommand = new RelayCommand(_ => CloseBooks());
            RefreshCommand = new AsyncRelayCommand(async _ => await LoadJournalEntriesAsync());

            RunSafe(LoadJournalEntriesAsync);
        }

        public ObservableCollection<JournalEntry> JournalEntries
        {
            get => _journalEntries;
            set => SetProperty(ref _journalEntries, value);
        }

        public JournalEntry? SelectedEntry
        {
            get => _selectedEntry;
            set => SetProperty(ref _selectedEntry, value);
        }

        public string FilterText
        {
            get => _filterText;
            set { SetProperty(ref _filterText, value); ApplyFilter(); }
        }

        /// <summary>Matches journal number, description, source type, exact amount, or date.</summary>
        private void ApplyFilter()
        {
            var filtered = _allEntries.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(_filterText))
            {
                string text = _filterText.Trim();
                bool isAmount = decimal.TryParse(text, out decimal amount);
                bool isDate = DateTime.TryParse(text, out DateTime date);

                filtered = _allEntries.Where(je =>
                    je.JournalNumber.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    je.Description.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    je.SourceType.ToString().Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    (isAmount && Math.Abs(je.TotalDebits - amount) < 0.005m) ||
                    (isDate && je.EntryDate.Date == date.Date));
            }
            JournalEntries = new ObservableCollection<JournalEntry>(filtered);
        }

        public ICommand NewEntryCommand { get; }
        public ICommand EditEntryCommand { get; }
        public ICommand PostEntryCommand { get; }
        public ICommand VoidEntryCommand { get; }
        public ICommand DeleteDraftCommand { get; }
        public ICommand CloseBooksCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadJournalEntriesAsync()
        {
            try
            {
                _allEntries = await _context.JournalEntries
                    .Include(je => je.JournalEntryLines)
                        .ThenInclude(jel => jel.Account)
                    .OrderByDescending(je => je.EntryDate)
                    .ThenByDescending(je => je.Id)
                    .ToListAsync();

                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Load Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewEntry()
        {
            var window = new JournalEntryEditorWindow(_context, _postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadJournalEntriesAsync);
        }

        private void EditEntry()
        {
            if (SelectedEntry == null) return;

            var window = new JournalEntryEditorWindow(_context, _postingService, SelectedEntry)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadJournalEntriesAsync);
        }

        private async Task PostEntryAsync()
        {
            if (SelectedEntry == null) return;

            try
            {
                await _postingService.PostManualEntryAsync(SelectedEntry);
                await LoadJournalEntriesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Post Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task VoidEntryAsync()
        {
            if (SelectedEntry == null) return;

            var confirm = MessageBox.Show(
                $"Void journal entry {SelectedEntry.JournalNumber}?\n\n" +
                "A reversing entry will be posted. The original entry is kept for the audit trail.",
                "Void Entry", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                await _postingService.VoidManualEntryAsync(SelectedEntry, "Voided by user");
                await LoadJournalEntriesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Void Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task DeleteDraftAsync()
        {
            if (SelectedEntry == null || SelectedEntry.IsPosted) return;

            var confirm = MessageBox.Show(
                $"Delete draft entry {SelectedEntry.JournalNumber}? Drafts are not posted, so no ledger impact.",
                "Delete Draft", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                _context.JournalEntries.Remove(SelectedEntry);
                await _context.SaveChangesAsync();
                await LoadJournalEntriesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Delete Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CloseBooks()
        {
            var window = new CloseBooksWindow(_postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadJournalEntriesAsync);
        }
    }
}
