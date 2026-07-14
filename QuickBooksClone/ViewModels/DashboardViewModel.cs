using QuickBooksClone.Data;
using QuickBooksClone.Data.Repositories;
using QuickBooksClone.Core.Models;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class DashboardViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private int _totalCustomers;
        private int _totalVendors;
        private int _totalInvoices;
        private decimal _totalRevenue;
        private decimal _totalExpenses;
        private decimal _accountsReceivable;
        private decimal _accountsPayable;

        public DashboardViewModel(AccountingDbContext context)
        {
            _context = context;
            RunSafe(LoadDashboardDataAsync);
        }

        public int TotalCustomers
        {
            get => _totalCustomers;
            set => SetProperty(ref _totalCustomers, value);
        }

        public int TotalVendors
        {
            get => _totalVendors;
            set => SetProperty(ref _totalVendors, value);
        }

        public int TotalInvoices
        {
            get => _totalInvoices;
            set => SetProperty(ref _totalInvoices, value);
        }

        public decimal TotalRevenue
        {
            get => _totalRevenue;
            set => SetProperty(ref _totalRevenue, value);
        }

        public decimal TotalExpenses
        {
            get => _totalExpenses;
            set => SetProperty(ref _totalExpenses, value);
        }

        public decimal AccountsReceivable
        {
            get => _accountsReceivable;
            set => SetProperty(ref _accountsReceivable, value);
        }

        public decimal AccountsPayable
        {
            get => _accountsPayable;
            set => SetProperty(ref _accountsPayable, value);
        }

        public decimal NetIncome => TotalRevenue - TotalExpenses;

        private async Task LoadDashboardDataAsync()
        {
            TotalCustomers = await _context.Customers.CountAsync();
            TotalVendors = await _context.Vendors.CountAsync();
            TotalInvoices = await _context.Invoices.CountAsync();

            // Calculate totals
            var revenueAccount = await _context.Accounts
                .Where(a => a.Type == AccountType.Revenue)
                .ToListAsync();
            TotalRevenue = revenueAccount.Sum(a => a.Balance);

            var expenseAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Expense)
                .ToListAsync();
            TotalExpenses = expenseAccounts.Sum(a => a.Balance);

            // A/R and A/P
            var arAccount = await _context.Accounts
                .FirstOrDefaultAsync(a => a.AccountNumber == "1200");
            AccountsReceivable = arAccount?.Balance ?? 0;

            var apAccount = await _context.Accounts
                .FirstOrDefaultAsync(a => a.AccountNumber == "2000");
            AccountsPayable = apAccount?.Balance ?? 0;

            OnPropertyChanged(nameof(NetIncome));
        }
    }
}
