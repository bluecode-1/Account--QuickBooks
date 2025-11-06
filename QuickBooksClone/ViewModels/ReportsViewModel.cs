using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class ReportsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Account> _balanceSheet = new();
        private ObservableCollection<Account> _profitAndLoss = new();
        private string _reportType = "Balance Sheet";

        public ReportsViewModel(AccountingDbContext context)
        {
            _context = context;
            _ = LoadReportsAsync();
        }

        public string ReportType
        {
            get => _reportType;
            set => SetProperty(ref _reportType, value);
        }

        public ObservableCollection<Account> BalanceSheet
        {
            get => _balanceSheet;
            set => SetProperty(ref _balanceSheet, value);
        }

        public ObservableCollection<Account> ProfitAndLoss
        {
            get => _profitAndLoss;
            set => SetProperty(ref _profitAndLoss, value);
        }

        private async Task LoadReportsAsync()
        {
            // Balance Sheet: Assets, Liabilities, Equity
            var bsAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Asset ||
                           a.Type == AccountType.Liability ||
                           a.Type == AccountType.Equity)
                .OrderBy(a => a.Type)
                .ThenBy(a => a.AccountNumber)
                .ToListAsync();

            BalanceSheet = new ObservableCollection<Account>(bsAccounts);

            // P&L: Revenue and Expenses
            var plAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Revenue ||
                           a.Type == AccountType.Expense)
                .OrderBy(a => a.Type)
                .ThenBy(a => a.AccountNumber)
                .ToListAsync();

            ProfitAndLoss = new ObservableCollection<Account>(plAccounts);
        }
    }
}
