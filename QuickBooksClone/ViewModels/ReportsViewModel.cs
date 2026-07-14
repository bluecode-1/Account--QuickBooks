using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Services;
using QuickBooksClone.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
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
        private PnLPeriodGranularity _selectedGranularity = PnLPeriodGranularity.Monthly;
        private int _ten99Year = DateTime.Today.Year;
        private string _fiscalYearNote = string.Empty;
        private int _selectedTabIndex;

        private ObservableCollection<PnLRow> _pnlRows = new();
        private DataView? _pnlPeriodView;
        private DataView? _pnlByClassView;
        private ObservableCollection<MemorizedReport> _memorizedReports = new();
        private MemorizedReport? _selectedMemorized;
        private ObservableCollection<BalanceSheetRow> _balanceSheetRows = new();
        private ObservableCollection<CashFlowRow> _cashFlowRows = new();
        private ObservableCollection<TrialBalanceRow> _trialBalanceRows = new();
        private ObservableCollection<GeneralLedgerRow> _generalLedgerRows = new();
        private ObservableCollection<AgingRow> _arAgingRows = new();
        private ObservableCollection<AgingRow> _apAgingRows = new();
        private ObservableCollection<SalesTaxRow> _salesTaxRows = new();
        private ObservableCollection<Ten99Row> _ten99Rows = new();

        private decimal _totalRevenue;
        private decimal _totalExpenses;
        private decimal _totalAssets;
        private decimal _totalLiabilitiesAndEquity;
        private decimal _trialBalanceDebits;
        private decimal _trialBalanceCredits;
        private decimal _beginningCash;
        private decimal _netCashChange;
        private decimal _endingCash;

        public ReportsViewModel(AccountingDbContext context, ReportingService reportingService, PostingService postingService)
        {
            _context = context;
            _reportingService = reportingService;
            _postingService = postingService;

            _startDate = new DateTime(DateTime.Today.Year, 1, 1);
            _endDate = DateTime.Today;

            RunReportsCommand = new AsyncRelayCommand(async _ => await RunReportsAsync());
            ExportCsvCommand = new RelayCommand(_ => ExportCsv());
            PrintCommand = new RelayCommand(_ => Print());
            MemorizeCommand = new AsyncRelayCommand(async _ => await MemorizeAsync());
            LoadMemorizedCommand = new AsyncRelayCommand(async _ => await LoadMemorizedAsync(), _ => SelectedMemorized != null);
            DeleteMemorizedCommand = new AsyncRelayCommand(async _ => await DeleteMemorizedAsync(), _ => SelectedMemorized != null);

            RunSafe(InitializeAsync);
        }

        // ----- report parameters -----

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

        public Array GranularityOptions => Enum.GetValues(typeof(PnLPeriodGranularity));

        public PnLPeriodGranularity SelectedGranularity
        {
            get => _selectedGranularity;
            set => SetProperty(ref _selectedGranularity, value);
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

        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set => SetProperty(ref _selectedTabIndex, value);
        }

        // ----- report data -----

        public ObservableCollection<PnLRow> PnLRows
        {
            get => _pnlRows;
            set => SetProperty(ref _pnlRows, value);
        }

        public DataView? PnLPeriodView
        {
            get => _pnlPeriodView;
            set => SetProperty(ref _pnlPeriodView, value);
        }

        public DataView? PnLByClassView
        {
            get => _pnlByClassView;
            set => SetProperty(ref _pnlByClassView, value);
        }

        public ObservableCollection<MemorizedReport> MemorizedReports
        {
            get => _memorizedReports;
            set => SetProperty(ref _memorizedReports, value);
        }

        public MemorizedReport? SelectedMemorized
        {
            get => _selectedMemorized;
            set => SetProperty(ref _selectedMemorized, value);
        }

        public ObservableCollection<BalanceSheetRow> BalanceSheetRows
        {
            get => _balanceSheetRows;
            set => SetProperty(ref _balanceSheetRows, value);
        }

        public ObservableCollection<CashFlowRow> CashFlowRows
        {
            get => _cashFlowRows;
            set => SetProperty(ref _cashFlowRows, value);
        }

        public ObservableCollection<TrialBalanceRow> TrialBalanceRows
        {
            get => _trialBalanceRows;
            set => SetProperty(ref _trialBalanceRows, value);
        }

        public ObservableCollection<GeneralLedgerRow> GeneralLedgerRows
        {
            get => _generalLedgerRows;
            set => SetProperty(ref _generalLedgerRows, value);
        }

        public ObservableCollection<AgingRow> ARAgingRows
        {
            get => _arAgingRows;
            set => SetProperty(ref _arAgingRows, value);
        }

        public ObservableCollection<AgingRow> APAgingRows
        {
            get => _apAgingRows;
            set => SetProperty(ref _apAgingRows, value);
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

        // ----- totals -----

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

        public decimal TotalAssets
        {
            get => _totalAssets;
            set => SetProperty(ref _totalAssets, value);
        }

        public decimal TotalLiabilitiesAndEquity
        {
            get => _totalLiabilitiesAndEquity;
            set => SetProperty(ref _totalLiabilitiesAndEquity, value);
        }

        public decimal TrialBalanceDebits
        {
            get => _trialBalanceDebits;
            set => SetProperty(ref _trialBalanceDebits, value);
        }

        public decimal TrialBalanceCredits
        {
            get => _trialBalanceCredits;
            set => SetProperty(ref _trialBalanceCredits, value);
        }

        public decimal BeginningCash
        {
            get => _beginningCash;
            set => SetProperty(ref _beginningCash, value);
        }

        public decimal NetCashChange
        {
            get => _netCashChange;
            set => SetProperty(ref _netCashChange, value);
        }

        public decimal EndingCash
        {
            get => _endingCash;
            set => SetProperty(ref _endingCash, value);
        }

        public ICommand RunReportsCommand { get; }
        public ICommand ExportCsvCommand { get; }
        public ICommand PrintCommand { get; }
        public ICommand MemorizeCommand { get; }
        public ICommand LoadMemorizedCommand { get; }
        public ICommand DeleteMemorizedCommand { get; }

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

                // P&L by period (uses the end date's year)
                var periodReport = await _reportingService.GetPnLByPeriodAsync(EndDate.Year, SelectedGranularity);
                PnLPeriodView = BuildPeriodTable(periodReport).DefaultView;

                // P&L by class (segmented)
                var classReport = await _reportingService.GetPnLByClassAsync(StartDate, EndDate);
                PnLByClassView = BuildPeriodTable(classReport).DefaultView;

                // Memorized reports list
                MemorizedReports = new ObservableCollection<MemorizedReport>(
                    await _context.MemorizedReports.OrderBy(m => m.Name).ToListAsync());

                // Balance Sheet as of the end date
                var balanceSheet = await _reportingService.GetBalanceSheetAsync(EndDate);
                BalanceSheetRows = new ObservableCollection<BalanceSheetRow>(balanceSheet);
                TotalAssets = balanceSheet.Where(r => r.Section == "Assets").Sum(r => r.Amount);
                TotalLiabilitiesAndEquity = balanceSheet.Where(r => r.Section != "Assets").Sum(r => r.Amount);

                // Statement of Cash Flows
                var cashFlow = await _reportingService.GetCashFlowAsync(StartDate, EndDate);
                CashFlowRows = new ObservableCollection<CashFlowRow>(cashFlow.Rows);
                BeginningCash = cashFlow.BeginningCash;
                NetCashChange = cashFlow.NetChange;
                EndingCash = cashFlow.EndingCash;

                // Trial Balance as of the end date
                var trialBalance = await _reportingService.GetTrialBalanceAsync(EndDate);
                TrialBalanceRows = new ObservableCollection<TrialBalanceRow>(trialBalance);
                TrialBalanceDebits = trialBalance.Sum(r => r.Debit);
                TrialBalanceCredits = trialBalance.Sum(r => r.Credit);

                // General Ledger for the range
                var ledger = await _reportingService.GetGeneralLedgerAsync(StartDate, EndDate);
                GeneralLedgerRows = new ObservableCollection<GeneralLedgerRow>(ledger);

                // Aging as of the end date
                ARAgingRows = new ObservableCollection<AgingRow>(await _reportingService.GetARAgingAsync(EndDate));
                APAgingRows = new ObservableCollection<AgingRow>(await _reportingService.GetAPAgingAsync(EndDate));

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

        private static DataTable BuildPeriodTable(PnLPeriodReport report)
        {
            var table = new DataTable();
            table.Columns.Add("Section", typeof(string));
            table.Columns.Add("Account", typeof(string));
            foreach (var period in report.PeriodNames)
                table.Columns.Add(period, typeof(decimal));
            table.Columns.Add("Total", typeof(decimal));

            foreach (var row in report.Rows)
            {
                var values = new object[2 + row.Amounts.Length + 1];
                values[0] = row.Section;
                values[1] = row.AccountName;
                for (int i = 0; i < row.Amounts.Length; i++)
                    values[2 + i] = row.Amounts[i];
                values[^1] = row.Total;
                table.Rows.Add(values);
            }

            return table;
        }

        // ----- export -----

        private (string Title, string[] Headers, List<object?[]> Rows) GetActiveReport()
        {
            string range = $"{StartDate:d} - {EndDate:d}";

            switch (SelectedTabIndex)
            {
                case 0: // P&L
                    var pnlRows = PnLRows.Select(r => new object?[] { r.Section, r.AccountName, r.Amount }).ToList();
                    pnlRows.Add(new object?[] { "Summary", "TOTAL REVENUE", TotalRevenue });
                    pnlRows.Add(new object?[] { "Summary", "TOTAL EXPENSES", TotalExpenses });
                    pnlRows.Add(new object?[] { "Summary", "NET INCOME", NetIncome });
                    return ($"Profit & Loss ({SelectedBasis} Basis) {range}",
                        new[] { "Section", "Account", "Amount" }, pnlRows);

                case 1: // P&L by period
                    if (PnLPeriodView?.Table == null)
                        return ("Profit & Loss by Period", Array.Empty<string>(), new List<object?[]>());
                    var table = PnLPeriodView.Table;
                    var headers = table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray();
                    var periodRows = table.Rows.Cast<DataRow>()
                        .Select(r => r.ItemArray.Select(v => v == DBNull.Value ? null : v).ToArray())
                        .ToList();
                    return ($"Profit & Loss by Period ({SelectedGranularity}) {EndDate.Year}", headers, periodRows);

                case 2: // Balance Sheet
                    var bsRows = BalanceSheetRows.Select(r => new object?[] { r.Section, r.AccountName, r.Amount }).ToList();
                    bsRows.Add(new object?[] { "Summary", "TOTAL ASSETS", TotalAssets });
                    bsRows.Add(new object?[] { "Summary", "TOTAL LIABILITIES + EQUITY", TotalLiabilitiesAndEquity });
                    return ($"Balance Sheet as of {EndDate:d}",
                        new[] { "Section", "Account", "Amount" }, bsRows);

                case 3: // Cash Flows
                    var cfRows = CashFlowRows.Select(r => new object?[] { r.Section, r.Description, r.Amount }).ToList();
                    cfRows.Add(new object?[] { "Summary", "Net change in cash", NetCashChange });
                    cfRows.Add(new object?[] { "Summary", "Beginning cash", BeginningCash });
                    cfRows.Add(new object?[] { "Summary", "Ending cash", EndingCash });
                    return ($"Statement of Cash Flows {range}",
                        new[] { "Section", "Description", "Amount" }, cfRows);

                case 4: // Trial Balance
                    var tbRows = TrialBalanceRows.Select(r => new object?[] { r.AccountNumber, r.AccountName, r.Debit, r.Credit }).ToList();
                    tbRows.Add(new object?[] { "", "TOTALS", TrialBalanceDebits, TrialBalanceCredits });
                    return ($"Trial Balance as of {EndDate:d}",
                        new[] { "Account #", "Account", "Debit", "Credit" }, tbRows);

                case 5: // General Ledger
                    return ($"General Ledger {range}",
                        new[] { "Account", "Date", "Journal #", "Description", "Debit", "Credit", "Balance" },
                        GeneralLedgerRows.Select(r => new object?[]
                            { r.Account, r.Date, r.JournalNumber, r.Description, r.Debit, r.Credit, r.Balance }).ToList());

                case 6: // A/R Aging
                    return ($"A-R Aging as of {EndDate:d}", AgingHeaders(),
                        ARAgingRows.Select(AgingValues).ToList());

                case 7: // A/P Aging
                    return ($"A-P Aging as of {EndDate:d}", AgingHeaders(),
                        APAgingRows.Select(AgingValues).ToList());

                case 8: // Sales Tax Liability
                    return ($"Sales Tax Liability {range}",
                        new[] { "Tax", "Jurisdiction", "Agency", "Rate %", "Taxable Sales", "Tax Collected" },
                        SalesTaxRows.Select(r => new object?[]
                            { r.TaxRateName, r.Jurisdiction, r.Agency, r.RatePercent, r.TaxableSales, r.TaxCollected }).ToList());

                case 9: // 1099 Summary
                    return ($"1099 Summary {Ten99Year}",
                        new[] { "Vendor", "Tax ID", "Form", "W-9 on File", "Total Paid", "Meets $600 Threshold" },
                        Ten99Rows.Select(r => new object?[]
                            { r.VendorName, r.TaxId, r.Form, r.W9OnFile, r.TotalPaid, r.MeetsThreshold }).ToList());

                default: // P&L by Class
                    if (PnLByClassView?.Table == null)
                        return ("Profit & Loss by Class", Array.Empty<string>(), new List<object?[]>());
                    var classTable = PnLByClassView.Table;
                    var classHeaders = classTable.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray();
                    var classRows = classTable.Rows.Cast<DataRow>()
                        .Select(r => r.ItemArray.Select(v => v == DBNull.Value ? null : v).ToArray())
                        .ToList();
                    return ($"Profit & Loss by Class {range}", classHeaders, classRows);
            }

            static string[] AgingHeaders() => new[]
                { "Name", "Doc #", "Date", "Due Date", "Current", "1-30", "31-60", "61-90", "Over 90", "Balance" };

            static object?[] AgingValues(AgingRow r) => new object?[]
                { r.Name, r.DocumentNumber, r.Date, r.DueDate, r.Current, r.Days1To30, r.Days31To60, r.Days61To90, r.Over90, r.Balance };
        }

        private void ExportCsv()
        {
            var (title, headers, rows) = GetActiveReport();
            if (headers.Length == 0) return;

            string safeName = string.Join("_", title.Split(System.IO.Path.GetInvalidFileNameChars()));
            ReportExporter.ExportCsv($"{safeName}.csv", headers, rows);
        }

        private void Print()
        {
            var (title, headers, rows) = GetActiveReport();
            if (headers.Length == 0) return;

            ReportExporter.Print(title,
                $"Generated {DateTime.Now:g} | Range {StartDate:d} - {EndDate:d}",
                headers, rows);
        }

        // ----- memorized reports -----

        private static readonly string[] TabNames =
        {
            "Profit & Loss", "P&L by Period", "Balance Sheet", "Cash Flows", "Trial Balance",
            "General Ledger", "A/R Aging", "A/P Aging", "Sales Tax", "1099 Summary", "P&L by Class"
        };

        private async Task MemorizeAsync()
        {
            string tabName = SelectedTabIndex >= 0 && SelectedTabIndex < TabNames.Length
                ? TabNames[SelectedTabIndex]
                : "Report";

            var window = new MemorizeReportWindow($"{tabName} ({StartDate:MM/dd/yyyy} - {EndDate:MM/dd/yyyy})")
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() != true) return;

            _context.MemorizedReports.Add(new MemorizedReport
            {
                Name = window.ReportName,
                TabIndex = SelectedTabIndex,
                StartDate = StartDate,
                EndDate = EndDate,
                Basis = (int)SelectedBasis,
                Granularity = (int)SelectedGranularity,
                Ten99Year = Ten99Year
            });
            await _context.SaveChangesAsync();

            MemorizedReports = new ObservableCollection<MemorizedReport>(
                await _context.MemorizedReports.OrderBy(m => m.Name).ToListAsync());
        }

        private async Task LoadMemorizedAsync()
        {
            if (SelectedMemorized == null) return;

            StartDate = SelectedMemorized.StartDate;
            EndDate = SelectedMemorized.EndDate;
            SelectedBasis = (ReportBasis)SelectedMemorized.Basis;
            SelectedGranularity = (PnLPeriodGranularity)SelectedMemorized.Granularity;
            Ten99Year = SelectedMemorized.Ten99Year;
            SelectedTabIndex = SelectedMemorized.TabIndex;

            await RunReportsAsync();
        }

        private async Task DeleteMemorizedAsync()
        {
            if (SelectedMemorized == null) return;

            _context.MemorizedReports.Remove(SelectedMemorized);
            await _context.SaveChangesAsync();
            MemorizedReports = new ObservableCollection<MemorizedReport>(
                await _context.MemorizedReports.OrderBy(m => m.Name).ToListAsync());
        }
    }
}
