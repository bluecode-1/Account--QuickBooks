using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class BillsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Bill> _bills = new();

        public BillsViewModel(AccountingDbContext context)
        {
            _context = context;
            _ = LoadBillsAsync();
        }

        public ObservableCollection<Bill> Bills
        {
            get => _bills;
            set => SetProperty(ref _bills, value);
        }

        private async Task LoadBillsAsync()
        {
            var bills = await _context.Bills
                .Include(b => b.Vendor)
                .Include(b => b.BillLines)
                .OrderByDescending(b => b.BillDate)
                .ToListAsync();

            Bills = new ObservableCollection<Bill>(bills);
        }
    }
}
