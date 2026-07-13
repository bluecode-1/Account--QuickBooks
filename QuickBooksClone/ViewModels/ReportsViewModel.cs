using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class ReportsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly ReportingService _reportingService;
        private readonly PostingService _postingService;

        private DateTime _startDate;
        private DateTime _endDate;
        private ReportBasis _selectedBasis = ReportBasis.Accrual;
        private int _ten99Year = DateTime.Today.Year;
        private string _fiscalYearNote = string.Empty;

        private ObservableCollection<PnLRow> _pnlRows = new();
        private ObservableCollection<Account> _balanceSheet = new();
        private ObservableCollection<SalesTaxRow> _salesTaxRows = new();
        private ObservableCollection<Ten99Row> _ten99Rows = new();

        private decimal _totalRevenue;
        private decimal _totalExpenses;

        public ReportsViewModel(AccountingDbContext context, ReportingService reportingService, PostingService postingService)
        {
            _context = context;
            _reportingService = reportingService;
            _postingService = postingService;

            _startDate = new DateTime(DateTime.Today.Year, 1, 1);
            _endDate = DateTime.Today;

            RunReportsCommand = new RelayCommand(async _ => await RunReportsAsync());

            _ = InitializeAsync();
        }

        public DateTime StartDate
        {
            get => _startDate;
            set => SetProperty(ref _startDate, value);
        }

        public DateTime EndDate
        {
            get => _endDate;
            set => SetProperty(ref _endDate, value);
        }

        public Array BasisOptions => Enum.GetValues(typeof(ReportBasis));

        public ReportBasis SelectedBasis
        {
            get => _selectedBasis;
            set => SetProperty(ref _selectedBasis, value);
        }

        public int Ten99Year
        {
            get => _ten99Year;
            set => SetProperty(ref _ten99Year, value);
        }

        public string FiscalYearNote
        {
            get => _fiscalYearNote;
            set => SetProperty(ref _fiscalYearNote, value);
        }

        public ObservableCollection<PnLRow> PnLRows
        {
            get => _pnlRows;
            set => SetProperty(ref _pnlRows, value);
        }

        public ObservableCollection<Account> BalanceSheet
        {
            get => _balanceSheet;
            set => SetProperty(ref _balanceSheet, value);
        }

        public ObservableCollection<SalesTaxRow> SalesTaxRows
        {
            get => _salesTaxRows;
            set => SetProperty(ref _salesTaxRows, value);
        }

        public ObservableCollection<Ten99Row> Ten99Rows
        {
            get => _ten99Rows;
            set => SetProperty(ref _ten99Rows, value);
        }

        public decimal TotalRevenue
        {
            get => _totalRevenue;
            set { SetProperty(ref _totalRevenue, value); OnPropertyChanged(nameof(NetIncome)); }
        }

        public decimal TotalExpenses
        {
            get => _totalExpenses;
            set { SetProperty(ref _totalExpenses, value); OnPropertyChanged(nameof(NetIncome)); }
        }

        public decimal NetIncome => TotalRevenue - TotalExpenses;

        public ICommand RunReportsCommand { get; }

        private async Task InitializeAsync()
        {
            try
            {
                // Default the date range to the current fiscal year (per company settings)
                var settings = await _postingService.GetSettingsAsync();
                int startMonth = Math.Clamp(settings.FiscalYearStartMonth, 1, 12);

                var today = DateTime.Today;
                var fyStart = new DateTime(today.Year, startMonth, 1);
                if (fyStart > today)
                    fyStart = fyStart.AddYears(-1);

                StartDate = fyStart;
                EndDate = today;
                FiscalYearNote = startMonth == 1
                    ? "Calendar-year filer (fiscal year starts January)"
                    : $"Fiscal year starts {fyStart:MMMM}";

                await RunReportsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Reports", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task RunReportsAsync()
        {
            try
            {
                // Profit & Loss on the selected basis
                var pnl = await _reportingService.GetProfitAndLossAsync(StartDate, EndDate, SelectedBasis);
                PnLRows = new ObservableCollection<PnLRow>(pnl);
                TotalRevenue = pnl.Where(r => r.Section == "Revenue").Sum(r => r.Amount);
                TotalExpenses = pnl.Where(r => r.Section == "Expenses").Sum(r => r.Amount);

                // Balance Sheet (always accrual, from the ledger as of now)
                var bsAccounts = await _context.Accounts
                    .Where(a => a.Type == AccountType.Asset ||
                               a.Type == AccountType.Liability ||
                               a.Type == AccountType.Equity)
                    .OrderBy(a => a.Type)
                    .ThenBy(a => a.AccountNumber)
                    .ToListAsync();
                BalanceSheet = new ObservableCollection<Account>(bsAccounts);

                // Sales Tax Liability by jurisdiction
                var salesTax = await _reportingService.GetSalesTaxLiabilityAsync(StartDate, EndDate);
                SalesTaxRows = new ObservableCollection<SalesTaxRow>(salesTax);

                // 1099 summary for the selected calendar year
                var ten99 = await _reportingService.Get1099SummaryAsync(Ten99Year);
                Ten99Rows = new ObservableCollection<Ten99Row>(ten99);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Reports", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
