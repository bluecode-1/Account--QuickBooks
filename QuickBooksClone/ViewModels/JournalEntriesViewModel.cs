using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class JournalEntriesViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<JournalEntry> _journalEntries = new();

        public JournalEntriesViewModel(AccountingDbContext context)
        {
            _context = context;
            _ = LoadJournalEntriesAsync();
        }

        public ObservableCollection<JournalEntry> JournalEntries
        {
            get => _journalEntries;
            set => SetProperty(ref _journalEntries, value);
        }

        private async Task LoadJournalEntriesAsync()
        {
            var entries = await _context.JournalEntries
                .Include(je => je.JournalEntryLines)
                    .ThenInclude(jel => jel.Account)
                .OrderByDescending(je => je.EntryDate)
                .ToListAsync();

            JournalEntries = new ObservableCollection<JournalEntry>(entries);
        }
    }
}
