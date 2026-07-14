using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace QuickBooksClone.Data.Services
{
    public enum ReportBasis
    {
        Accrual,
        Cash
    }

    public class PnLRow
    {
        public string Section { get; init; } = string.Empty;   // "Revenue" or "Expenses"
        public string AccountName { get; init; } = string.Empty;
        public decimal Amount { get; init; }
    }

    public class SalesTaxRow
    {
        public string TaxRateName { get; init; } = string.Empty;
        public string Jurisdiction { get; init; } = string.Empty;
        public string Agency { get; init; } = string.Empty;
        public decimal RatePercent { get; init; }
        public decimal TaxableSales { get; init; }
        public decimal TaxCollected { get; init; }
    }

    public class Ten99Row
    {
        public string VendorName { get; init; } = string.Empty;
        public string TaxId { get; init; } = string.Empty;
        public string Form { get; init; } = string.Empty;
        public bool W9OnFile { get; init; }
        public decimal TotalPaid { get; init; }

        /// <summary>1099 filing is generally required at $600 or more per calendar year.</summary>
        public bool MeetsThreshold => TotalPaid >= 600m;
    }

    public class TrialBalanceRow
    {
        public string AccountNumber { get; init; } = string.Empty;
        public string AccountName { get; init; } = string.Empty;
        public decimal Debit { get; init; }
        public decimal Credit { get; init; }
    }

    public class GeneralLedgerRow
    {
        public string Account { get; init; } = string.Empty;
        public DateTime? Date { get; init; }
        public string JournalNumber { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public decimal? Debit { get; init; }
        public decimal? Credit { get; init; }
        public decimal Balance { get; init; }
    }

    public class AgingRow
    {
        public string Name { get; init; } = string.Empty;          // customer or vendor
        public string DocumentNumber { get; init; } = string.Empty; // invoice or bill number
        public DateTime Date { get; init; }
        public DateTime DueDate { get; init; }
        public decimal Current { get; init; }
        public decimal Days1To30 { get; init; }
        public decimal Days31To60 { get; init; }
        public decimal Days61To90 { get; init; }
        public decimal Over90 { get; init; }
        public decimal Balance { get; init; }
    }

    public class BalanceSheetRow
    {
        public string Section { get; init; } = string.Empty;       // Assets / Liabilities / Equity
        public string AccountName { get; init; } = string.Empty;
        public decimal Amount { get; init; }
    }

    public class CashFlowRow
    {
        public string Section { get; init; } = string.Empty;       // Operating / Investing / Financing
        public string Description { get; init; } = string.Empty;
        public decimal Amount { get; init; }
    }

    public class CashFlowReport
    {
        public List<CashFlowRow> Rows { get; init; } = new();
        public decimal BeginningCash { get; init; }
        public decimal NetChange { get; init; }
        public decimal EndingCash { get; init; }
    }

    public enum PnLPeriodGranularity
    {
        Monthly,
        Quarterly,
        YearOverYear
    }

    public class PnLPeriodRow
    {
        public string Section { get; init; } = string.Empty;
        public string AccountName { get; init; } = string.Empty;
        public decimal[] Amounts { get; init; } = Array.Empty<decimal>();
        public decimal Total { get; init; }
    }

    public class PnLPeriodReport
    {
        public List<string> PeriodNames { get; init; } = new();
        public List<PnLPeriodRow> Rows { get; init; } = new();
    }

    public class StatementRow
    {
        public DateTime Date { get; init; }
        public string Type { get; init; } = string.Empty;       // Invoice / Payment
        public string Number { get; init; } = string.Empty;
        public decimal? Charge { get; init; }
        public decimal? Payment { get; init; }
        public decimal Balance { get; init; }
    }

    public class CustomerStatement
    {
        public string CustomerName { get; init; } = string.Empty;
        public decimal OpeningBalance { get; init; }
        public List<StatementRow> Rows { get; init; } = new();
        public decimal EndingBalance { get; init; }
    }

    /// <summary>
    /// Report queries: Profit &amp; Loss on either accounting basis,
    /// Sales Tax Liability by jurisdiction, and 1099 vendor payment summary.
    /// </summary>
    public class ReportingService
    {
        private readonly AccountingDbContext _context;

        public ReportingService(AccountingDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Profit &amp; Loss for a date range.
        /// Accrual: income/expenses recognized when invoices and bills post.
        /// Cash: income recognized when customer payments are received,
        /// expenses when vendor payments are made (payments allocated
        /// proportionally across the document's lines).
        /// </summary>
        public async Task<List<PnLRow>> GetProfitAndLossAsync(DateTime start, DateTime end, ReportBasis basis)
        {
            return basis == ReportBasis.Accrual
                ? await GetAccrualPnLAsync(start, end)
                : await GetCashPnLAsync(start, end);
        }

        private async Task<List<PnLRow>> GetAccrualPnLAsync(DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Include(l => l.JournalEntry)
                .Where(l => l.JournalEntry.IsPosted
                         && l.JournalEntry.EntryDate >= from
                         && l.JournalEntry.EntryDate < cutoff
                         && l.JournalEntry.SourceType != JournalSourceType.Closing)
                .ToListAsync();

            return lines
                .Where(l => l.Account.Type is AccountType.Revenue or AccountType.Expense)
                .GroupBy(l => l.Account)
                .Select(g => new PnLRow
                {
                    Section = g.Key.Type == AccountType.Revenue ? "Revenue" : "Expenses",
                    AccountName = $"{g.Key.AccountNumber} - {g.Key.Name}",
                    Amount = g.Key.Type == AccountType.Revenue
                        ? g.Sum(l => l.CreditAmount - l.DebitAmount)
                        : g.Sum(l => l.DebitAmount - l.CreditAmount)
                })
                .Where(r => r.Amount != 0)
                .OrderBy(r => r.Section == "Revenue" ? 0 : 1)
                .ThenBy(r => r.AccountName)
                .ToList();
        }

        private async Task<List<PnLRow>> GetCashPnLAsync(DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var accounts = await _context.Accounts.ToDictionaryAsync(a => a.Id);
            var defaultIncome = accounts.Values.First(a => a.AccountNumber == PostingService.DefaultIncomeNumber);
            var defaultExpense = accounts.Values.First(a => a.AccountNumber == PostingService.DefaultExpenseNumber);
            var purchaseTax = accounts.Values.First(a => a.AccountNumber == PostingService.PurchaseTaxExpenseNumber);

            var payments = await _context.Payments
                .Include(p => p.Applications).ThenInclude(a => a.Invoice!).ThenInclude(i => i.InvoiceLines)
                .Include(p => p.Applications).ThenInclude(a => a.Bill!).ThenInclude(b => b.BillLines)
                .Where(p => !p.IsVoided
                         && p.PaymentDate >= from
                         && p.PaymentDate < cutoff)
                .ToListAsync();

            var revenueByAccount = new Dictionary<int, decimal>();
            var expenseByAccount = new Dictionary<int, decimal>();

            foreach (var payment in payments)
            {
                foreach (var application in payment.Applications)
                {
                    if (payment.Type == PaymentType.CustomerPayment && application.Invoice != null)
                    {
                        var invoice = application.Invoice;
                        if (invoice.Total <= 0) continue;

                        // Allocate the payment across income lines by their share of the
                        // invoice total; the sales tax share is a liability, not income.
                        foreach (var line in invoice.InvoiceLines)
                        {
                            decimal share = line.Total / invoice.Total;
                            int accountId = line.AccountId ?? defaultIncome.Id;
                            revenueByAccount[accountId] = revenueByAccount.GetValueOrDefault(accountId)
                                                          + application.Amount * share;
                        }
                    }
                    else if (payment.Type == PaymentType.VendorPayment && application.Bill != null)
                    {
                        var bill = application.Bill;
                        if (bill.Total <= 0) continue;

                        foreach (var line in bill.BillLines)
                        {
                            decimal share = line.Total / bill.Total;
                            int accountId = line.AccountId ?? defaultExpense.Id;
                            expenseByAccount[accountId] = expenseByAccount.GetValueOrDefault(accountId)
                                                          + application.Amount * share;
                        }

                        if (bill.TaxAmount > 0)
                        {
                            decimal taxShare = bill.TaxAmount / bill.Total;
                            expenseByAccount[purchaseTax.Id] = expenseByAccount.GetValueOrDefault(purchaseTax.Id)
                                                               + application.Amount * taxShare;
                        }
                    }
                }
            }

            var rows = new List<PnLRow>();
            rows.AddRange(revenueByAccount
                .Where(kv => kv.Value != 0)
                .Select(kv => new PnLRow
                {
                    Section = "Revenue",
                    AccountName = $"{accounts[kv.Key].AccountNumber} - {accounts[kv.Key].Name}",
                    Amount = Math.Round(kv.Value, 2)
                }));
            rows.AddRange(expenseByAccount
                .Where(kv => kv.Value != 0)
                .Select(kv => new PnLRow
                {
                    Section = "Expenses",
                    AccountName = $"{accounts[kv.Key].AccountNumber} - {accounts[kv.Key].Name}",
                    Amount = Math.Round(kv.Value, 2)
                }));

            return rows
                .OrderBy(r => r.Section == "Revenue" ? 0 : 1)
                .ThenBy(r => r.AccountName)
                .ToList();
        }

        /// <summary>
        /// Sales Tax Liability by jurisdiction: taxable sales and tax collected
        /// per tax rate for posted, non-void invoices in the date range, with
        /// the agency each tax is remitted to.
        /// </summary>
        public async Task<List<SalesTaxRow>> GetSalesTaxLiabilityAsync(DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var invoices = await _context.Invoices
                .Include(i => i.InvoiceLines)
                .Include(i => i.TaxGroup!).ThenInclude(g => g.Components).ThenInclude(c => c.TaxRate)
                    .ThenInclude(r => r.AgencyVendor)
                .Where(i => i.Status != InvoiceStatus.Draft
                         && i.Status != InvoiceStatus.Void
                         && i.InvoiceDate >= from
                         && i.InvoiceDate < cutoff
                         && i.TaxRate > 0)
                .ToListAsync();

            // Accumulate per tax rate (jurisdiction)
            var buckets = new Dictionary<int, (TaxRate Rate, decimal Taxable, decimal Tax)>();
            decimal unspecifiedTaxable = 0, unspecifiedTax = 0;

            foreach (var invoice in invoices)
            {
                decimal taxable = invoice.TaxableSubTotal;
                if (taxable <= 0) continue;

                if (invoice.TaxGroup != null && invoice.TaxGroup.Components.Any())
                {
                    foreach (var component in invoice.TaxGroup.Components)
                    {
                        var rate = component.TaxRate;
                        var existing = buckets.GetValueOrDefault(rate.Id, (rate, 0m, 0m));
                        buckets[rate.Id] = (rate,
                            existing.Item2 + taxable,
                            existing.Item3 + Math.Round(taxable * rate.Rate / 100, 2));
                    }
                }
                else
                {
                    // Invoice taxed with a raw rate and no jurisdiction breakdown
                    unspecifiedTaxable += taxable;
                    unspecifiedTax += invoice.TaxAmount;
                }
            }

            var rows = buckets.Values
                .Select(b => new SalesTaxRow
                {
                    TaxRateName = b.Rate.Name,
                    Jurisdiction = b.Rate.Jurisdiction.ToString(),
                    Agency = b.Rate.AgencyVendor?.CompanyName ?? "(no agency assigned)",
                    RatePercent = b.Rate.Rate,
                    TaxableSales = b.Taxable,
                    TaxCollected = b.Tax
                })
                .OrderBy(r => r.TaxRateName)
                .ToList();

            if (unspecifiedTax > 0)
            {
                rows.Add(new SalesTaxRow
                {
                    TaxRateName = "(unspecified jurisdiction)",
                    Jurisdiction = "-",
                    Agency = "-",
                    RatePercent = 0,
                    TaxableSales = unspecifiedTaxable,
                    TaxCollected = unspecifiedTax
                });
            }

            return rows;
        }

        /// <summary>
        /// 1099 summary for a calendar year: total non-voided payments made to
        /// each 1099-flagged vendor, with tax ID, form type, and W-9 status.
        /// </summary>
        public async Task<List<Ten99Row>> Get1099SummaryAsync(int year)
        {
            var from = new DateTime(year, 1, 1);
            var cutoff = new DateTime(year + 1, 1, 1);

            var payments = await _context.Payments
                .Include(p => p.Vendor)
                .Where(p => p.Type == PaymentType.VendorPayment
                         && !p.IsVoided
                         && p.VendorId != null
                         && p.PaymentDate >= from
                         && p.PaymentDate < cutoff)
                .ToListAsync();

            return payments
                .Where(p => p.Vendor != null && p.Vendor.Is1099Vendor)
                .GroupBy(p => p.Vendor!)
                .Select(g => new Ten99Row
                {
                    VendorName = g.Key.CompanyName,
                    TaxId = string.IsNullOrWhiteSpace(g.Key.TaxId)
                        ? "(missing)"
                        : TaxIdFormatter.Format(g.Key.TaxId, g.Key.TaxIdType),
                    Form = g.Key.Form1099Type == Form1099Type.None
                        ? "1099-NEC"
                        : $"1099-{g.Key.Form1099Type}",
                    W9OnFile = g.Key.W9OnFile,
                    TotalPaid = g.Sum(p => p.Amount)
                })
                .OrderByDescending(r => r.TotalPaid)
                .ToList();
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        /// <summary>Balance with the account's normal sign (debit-normal for Assets/Expenses).</summary>
        private static decimal NormalBalance(Account account, decimal debits, decimal credits)
            => account.Type is AccountType.Asset or AccountType.Expense
                ? debits - credits
                : credits - debits;

        // ------------------------------------------------------------------
        // Trial Balance
        // ------------------------------------------------------------------

        /// <summary>
        /// Trial Balance as of a date: every account's net debit or credit
        /// balance from posted entries. Total debits always equal total credits.
        /// </summary>
        public async Task<List<TrialBalanceRow>> GetTrialBalanceAsync(DateTime asOf)
        {
            var cutoff = asOf.Date.AddDays(1);

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Where(l => l.JournalEntry.IsPosted && l.JournalEntry.EntryDate < cutoff)
                .ToListAsync();

            return lines
                .GroupBy(l => l.Account)
                .Select(g =>
                {
                    decimal net = g.Sum(l => l.DebitAmount) - g.Sum(l => l.CreditAmount);
                    return new TrialBalanceRow
                    {
                        AccountNumber = g.Key.AccountNumber,
                        AccountName = g.Key.Name,
                        Debit = net > 0 ? net : 0,
                        Credit = net < 0 ? -net : 0
                    };
                })
                .Where(r => r.Debit >= 0.005m || r.Credit >= 0.005m)
                .OrderBy(r => r.AccountNumber)
                .ToList();
        }

        // ------------------------------------------------------------------
        // General Ledger
        // ------------------------------------------------------------------

        /// <summary>
        /// General Ledger for a date range: every posted transaction grouped by
        /// account with an opening balance row and a running balance.
        /// </summary>
        public async Task<List<GeneralLedgerRow>> GetGeneralLedgerAsync(DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Include(l => l.JournalEntry)
                .Where(l => l.JournalEntry.IsPosted && l.JournalEntry.EntryDate < cutoff)
                .ToListAsync();

            var rows = new List<GeneralLedgerRow>();

            foreach (var accountGroup in lines.GroupBy(l => l.Account).OrderBy(g => g.Key.AccountNumber))
            {
                var account = accountGroup.Key;
                string display = $"{account.AccountNumber} - {account.Name}";

                var before = accountGroup.Where(l => l.JournalEntry.EntryDate < from).ToList();
                var inRange = accountGroup
                    .Where(l => l.JournalEntry.EntryDate >= from)
                    .OrderBy(l => l.JournalEntry.EntryDate)
                    .ThenBy(l => l.JournalEntryId)
                    .ThenBy(l => l.LineNumber)
                    .ToList();

                decimal opening = NormalBalance(account,
                    before.Sum(l => l.DebitAmount), before.Sum(l => l.CreditAmount));

                if (inRange.Count == 0 && Math.Abs(opening) < 0.005m)
                    continue;

                rows.Add(new GeneralLedgerRow
                {
                    Account = display,
                    Description = "Opening balance",
                    Balance = opening
                });

                decimal running = opening;
                foreach (var line in inRange)
                {
                    running += NormalBalance(account, line.DebitAmount, line.CreditAmount);
                    rows.Add(new GeneralLedgerRow
                    {
                        Account = display,
                        Date = line.JournalEntry.EntryDate,
                        JournalNumber = line.JournalEntry.JournalNumber,
                        Description = string.IsNullOrWhiteSpace(line.Description)
                            ? line.JournalEntry.Description
                            : line.Description,
                        Debit = line.DebitAmount != 0 ? line.DebitAmount : null,
                        Credit = line.CreditAmount != 0 ? line.CreditAmount : null,
                        Balance = running
                    });
                }
            }

            return rows;
        }

        // ------------------------------------------------------------------
        // A/R and A/P Aging
        // ------------------------------------------------------------------

        private static AgingRow BuildAgingRow(string name, string docNumber, DateTime date,
            DateTime dueDate, decimal balance, DateTime asOf)
        {
            int daysPastDue = (asOf.Date - dueDate.Date).Days;
            return new AgingRow
            {
                Name = name,
                DocumentNumber = docNumber,
                Date = date,
                DueDate = dueDate,
                Current = daysPastDue <= 0 ? balance : 0,
                Days1To30 = daysPastDue is >= 1 and <= 30 ? balance : 0,
                Days31To60 = daysPastDue is >= 31 and <= 60 ? balance : 0,
                Days61To90 = daysPastDue is >= 61 and <= 90 ? balance : 0,
                Over90 = daysPastDue > 90 ? balance : 0,
                Balance = balance
            };
        }

        /// <summary>A/R Aging: open customer invoices bucketed by days past due.</summary>
        public async Task<List<AgingRow>> GetARAgingAsync(DateTime asOf)
        {
            var invoices = await _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.InvoiceLines)
                .Where(i => i.Status != InvoiceStatus.Draft
                         && i.Status != InvoiceStatus.Void
                         && i.InvoiceDate < asOf.Date.AddDays(1))
                .ToListAsync();

            return invoices
                .Where(i => i.Balance > 0.005m)
                .Select(i => BuildAgingRow(i.Customer.CompanyName, i.InvoiceNumber,
                    i.InvoiceDate, i.DueDate, i.Balance, asOf))
                .OrderBy(r => r.Name)
                .ThenBy(r => r.DueDate)
                .ToList();
        }

        /// <summary>A/P Aging: unpaid vendor bills bucketed by days past due.</summary>
        public async Task<List<AgingRow>> GetAPAgingAsync(DateTime asOf)
        {
            var bills = await _context.Bills
                .Include(b => b.Vendor)
                .Include(b => b.BillLines)
                .Where(b => b.Status != BillStatus.Draft
                         && b.Status != BillStatus.Void
                         && b.BillDate < asOf.Date.AddDays(1))
                .ToListAsync();

            return bills
                .Where(b => b.Balance > 0.005m)
                .Select(b => BuildAgingRow(b.Vendor.CompanyName, b.BillNumber,
                    b.BillDate, b.DueDate, b.Balance, asOf))
                .OrderBy(r => r.Name)
                .ThenBy(r => r.DueDate)
                .ToList();
        }

        // ------------------------------------------------------------------
        // Balance Sheet (as of a date, from the ledger)
        // ------------------------------------------------------------------

        /// <summary>
        /// Balance Sheet as of a date. Includes a synthetic "Net Income" equity
        /// row for income/expenses not yet closed to Retained Earnings, so
        /// Assets = Liabilities + Equity always holds.
        /// </summary>
        public async Task<List<BalanceSheetRow>> GetBalanceSheetAsync(DateTime asOf)
        {
            var cutoff = asOf.Date.AddDays(1);

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Where(l => l.JournalEntry.IsPosted && l.JournalEntry.EntryDate < cutoff)
                .ToListAsync();

            var rows = new List<BalanceSheetRow>();
            decimal netIncome = 0;

            foreach (var group in lines.GroupBy(l => l.Account).OrderBy(g => g.Key.AccountNumber))
            {
                var account = group.Key;
                decimal balance = NormalBalance(account,
                    group.Sum(l => l.DebitAmount), group.Sum(l => l.CreditAmount));

                if (account.Type is AccountType.Revenue or AccountType.Expense)
                {
                    netIncome += account.Type == AccountType.Revenue ? balance : -balance;
                    continue;
                }

                if (Math.Abs(balance) < 0.005m) continue;

                rows.Add(new BalanceSheetRow
                {
                    Section = account.Type switch
                    {
                        AccountType.Asset => "Assets",
                        AccountType.Liability => "Liabilities",
                        _ => "Equity"
                    },
                    AccountName = $"{account.AccountNumber} - {account.Name}",
                    Amount = balance
                });
            }

            if (Math.Abs(netIncome) >= 0.005m)
            {
                rows.Add(new BalanceSheetRow
                {
                    Section = "Equity",
                    AccountName = "Net Income (not yet closed)",
                    Amount = netIncome
                });
            }

            return rows
                .OrderBy(r => r.Section == "Assets" ? 0 : r.Section == "Liabilities" ? 1 : 2)
                .ThenBy(r => r.AccountName)
                .ToList();
        }

        // ------------------------------------------------------------------
        // Profit & Loss by period
        // ------------------------------------------------------------------

        /// <summary>
        /// P&amp;L broken into period columns (accrual basis):
        /// Monthly (Jan-Dec of the year), Quarterly (Q1-Q4), or
        /// Year-over-Year (this year vs last year with the change).
        /// Ends with TOTAL REVENUE / TOTAL EXPENSES / NET INCOME summary rows.
        /// </summary>
        public async Task<PnLPeriodReport> GetPnLByPeriodAsync(int year, PnLPeriodGranularity granularity)
        {
            var (periodNames, periodCount, rangeStart, rangeEnd) = granularity switch
            {
                PnLPeriodGranularity.Monthly => (
                    Enumerable.Range(1, 12)
                        .Select(m => new DateTime(year, m, 1).ToString("MMM"))
                        .ToList(),
                    12, new DateTime(year, 1, 1), new DateTime(year + 1, 1, 1)),
                PnLPeriodGranularity.Quarterly => (
                    new List<string> { "Q1", "Q2", "Q3", "Q4" },
                    4, new DateTime(year, 1, 1), new DateTime(year + 1, 1, 1)),
                _ => (
                    new List<string> { year.ToString(), (year - 1).ToString(), "Change" },
                    3, new DateTime(year - 1, 1, 1), new DateTime(year + 1, 1, 1))
            };

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Include(l => l.JournalEntry)
                .Where(l => l.JournalEntry.IsPosted
                         && l.JournalEntry.SourceType != JournalSourceType.Closing
                         && l.JournalEntry.EntryDate >= rangeStart
                         && l.JournalEntry.EntryDate < rangeEnd)
                .ToListAsync();

            int PeriodIndex(DateTime date) => granularity switch
            {
                PnLPeriodGranularity.Monthly => date.Month - 1,
                PnLPeriodGranularity.Quarterly => (date.Month - 1) / 3,
                _ => date.Year == year ? 0 : 1
            };

            var rows = new List<PnLPeriodRow>();
            var summaryByPeriod = new decimal[2][]; // [0]=revenue, [1]=expenses
            summaryByPeriod[0] = new decimal[periodCount];
            summaryByPeriod[1] = new decimal[periodCount];

            foreach (var group in lines
                         .Where(l => l.Account.Type is AccountType.Revenue or AccountType.Expense)
                         .GroupBy(l => l.Account)
                         .OrderBy(g => g.Key.Type == AccountType.Revenue ? 0 : 1)
                         .ThenBy(g => g.Key.AccountNumber))
            {
                var account = group.Key;
                bool isRevenue = account.Type == AccountType.Revenue;
                var amounts = new decimal[periodCount];

                foreach (var line in group)
                {
                    int index = PeriodIndex(line.JournalEntry.EntryDate);
                    decimal amount = isRevenue
                        ? line.CreditAmount - line.DebitAmount
                        : line.DebitAmount - line.CreditAmount;
                    amounts[index] += amount;
                    summaryByPeriod[isRevenue ? 0 : 1][index] += amount;
                }

                if (granularity == PnLPeriodGranularity.YearOverYear)
                    amounts[2] = amounts[0] - amounts[1];

                decimal total = granularity == PnLPeriodGranularity.YearOverYear
                    ? amounts[0]
                    : amounts.Sum();

                if (amounts.All(a => a == 0)) continue;

                rows.Add(new PnLPeriodRow
                {
                    Section = isRevenue ? "Revenue" : "Expenses",
                    AccountName = $"{account.AccountNumber} - {account.Name}",
                    Amounts = amounts,
                    Total = total
                });
            }

            // Summary rows
            PnLPeriodRow BuildSummary(string name, Func<int, decimal> perPeriod)
            {
                var amounts = Enumerable.Range(0, periodCount).Select(perPeriod).ToArray();
                if (granularity == PnLPeriodGranularity.YearOverYear)
                    amounts[2] = amounts[0] - amounts[1];
                return new PnLPeriodRow
                {
                    Section = "Summary",
                    AccountName = name,
                    Amounts = amounts,
                    Total = granularity == PnLPeriodGranularity.YearOverYear ? amounts[0] : amounts.Sum()
                };
            }

            rows.Add(BuildSummary("TOTAL REVENUE", i => summaryByPeriod[0][i]));
            rows.Add(BuildSummary("TOTAL EXPENSES", i => summaryByPeriod[1][i]));
            rows.Add(BuildSummary("NET INCOME", i => summaryByPeriod[0][i] - summaryByPeriod[1][i]));

            return new PnLPeriodReport { PeriodNames = periodNames, Rows = rows };
        }

        // ------------------------------------------------------------------
        // Profit & Loss by Class (segmented reporting)
        // ------------------------------------------------------------------

        /// <summary>
        /// P&amp;L segmented by class/location tag (accrual): one column per
        /// class with activity plus "Unassigned", ending with summary rows.
        /// </summary>
        public async Task<PnLPeriodReport> GetPnLByClassAsync(DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var classes = await _context.TrackingClasses
                .OrderBy(c => c.Name)
                .ToListAsync();

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Include(l => l.JournalEntry)
                .Where(l => l.JournalEntry.IsPosted
                         && l.JournalEntry.SourceType != JournalSourceType.Closing
                         && l.JournalEntry.EntryDate >= from
                         && l.JournalEntry.EntryDate < cutoff)
                .ToListAsync();

            var pnlLines = lines
                .Where(l => l.Account.Type is AccountType.Revenue or AccountType.Expense)
                .ToList();

            // Columns: classes that have activity, then Unassigned, then Total
            var activeClassIds = pnlLines
                .Where(l => l.ClassId.HasValue)
                .Select(l => l.ClassId!.Value)
                .Distinct()
                .ToHashSet();
            var columns = classes.Where(c => activeClassIds.Contains(c.Id)).ToList();

            var periodNames = columns.Select(c => c.Name).ToList();
            periodNames.Add("Unassigned");
            int periodCount = periodNames.Count;

            int ColumnIndex(int? classId)
            {
                if (classId.HasValue)
                {
                    int index = columns.FindIndex(c => c.Id == classId.Value);
                    if (index >= 0) return index;
                }
                return periodCount - 1; // Unassigned
            }

            var rows = new List<PnLPeriodRow>();
            var revenueTotals = new decimal[periodCount];
            var expenseTotals = new decimal[periodCount];

            foreach (var group in pnlLines
                         .GroupBy(l => l.Account)
                         .OrderBy(g => g.Key.Type == AccountType.Revenue ? 0 : 1)
                         .ThenBy(g => g.Key.AccountNumber))
            {
                var account = group.Key;
                bool isRevenue = account.Type == AccountType.Revenue;
                var amounts = new decimal[periodCount];

                foreach (var line in group)
                {
                    decimal amount = isRevenue
                        ? line.CreditAmount - line.DebitAmount
                        : line.DebitAmount - line.CreditAmount;
                    int index = ColumnIndex(line.ClassId);
                    amounts[index] += amount;
                    if (isRevenue) revenueTotals[index] += amount;
                    else expenseTotals[index] += amount;
                }

                if (amounts.All(a => a == 0)) continue;

                rows.Add(new PnLPeriodRow
                {
                    Section = isRevenue ? "Revenue" : "Expenses",
                    AccountName = $"{account.AccountNumber} - {account.Name}",
                    Amounts = amounts,
                    Total = amounts.Sum()
                });
            }

            PnLPeriodRow Summary(string name, decimal[] values) => new()
            {
                Section = "Summary",
                AccountName = name,
                Amounts = values,
                Total = values.Sum()
            };

            rows.Add(Summary("TOTAL REVENUE", revenueTotals));
            rows.Add(Summary("TOTAL EXPENSES", expenseTotals));
            rows.Add(Summary("NET INCOME",
                Enumerable.Range(0, periodCount).Select(i => revenueTotals[i] - expenseTotals[i]).ToArray()));

            return new PnLPeriodReport { PeriodNames = periodNames, Rows = rows };
        }

        // ------------------------------------------------------------------
        // Customer statements
        // ------------------------------------------------------------------

        /// <summary>
        /// Balance-forward customer statement: opening balance, then every
        /// invoice (charge) and payment (credit) in the range with a running
        /// balance.
        /// </summary>
        public async Task<CustomerStatement> GetCustomerStatementAsync(int customerId, DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var customer = await _context.Customers.FirstAsync(c => c.Id == customerId);

            var invoices = await _context.Invoices
                .Include(i => i.InvoiceLines)
                .Where(i => i.CustomerId == customerId
                         && i.Status != InvoiceStatus.Draft
                         && i.Status != InvoiceStatus.Void
                         && i.InvoiceDate < cutoff)
                .ToListAsync();

            var payments = await _context.Payments
                .Where(p => p.CustomerId == customerId
                         && p.Type == PaymentType.CustomerPayment
                         && !p.IsVoided
                         && p.PaymentDate < cutoff)
                .ToListAsync();

            decimal opening =
                invoices.Where(i => i.InvoiceDate < from).Sum(i => i.Total)
                - payments.Where(p => p.PaymentDate < from).Sum(p => p.Amount);

            var activity = invoices
                .Where(i => i.InvoiceDate >= from)
                .Select(i => new { i.InvoiceDate, Type = "Invoice", Number = i.InvoiceNumber, Charge = (decimal?)i.Total, Payment = (decimal?)null })
                .Concat(payments
                    .Where(p => p.PaymentDate >= from)
                    .Select(p => new { InvoiceDate = p.PaymentDate, Type = "Payment", Number = p.PaymentNumber, Charge = (decimal?)null, Payment = (decimal?)p.Amount }))
                .OrderBy(a => a.InvoiceDate)
                .ThenBy(a => a.Type)
                .ToList();

            var rows = new List<StatementRow>();
            decimal running = opening;
            foreach (var entry in activity)
            {
                running += (entry.Charge ?? 0) - (entry.Payment ?? 0);
                rows.Add(new StatementRow
                {
                    Date = entry.InvoiceDate,
                    Type = entry.Type,
                    Number = entry.Number,
                    Charge = entry.Charge,
                    Payment = entry.Payment,
                    Balance = running
                });
            }

            return new CustomerStatement
            {
                CustomerName = customer.CompanyName,
                OpeningBalance = opening,
                Rows = rows,
                EndingBalance = running
            };
        }

        // ------------------------------------------------------------------
        // Statement of Cash Flows
        // ------------------------------------------------------------------

        /// <summary>
        /// Statement of Cash Flows for a date range (simplified direct method).
        /// Analyzes posted entries touching cash-equivalent accounts and
        /// classifies them as Operating, Investing (fixed/other asset
        /// counterparts), or Financing (long-term debt / equity counterparts).
        /// </summary>
        public async Task<CashFlowReport> GetCashFlowAsync(DateTime start, DateTime end)
        {
            var from = start.Date;
            var cutoff = end.Date.AddDays(1);

            var entries = await _context.JournalEntries
                .Include(e => e.JournalEntryLines).ThenInclude(l => l.Account)
                .Where(e => e.IsPosted && e.EntryDate < cutoff)
                .ToListAsync();

            decimal CashDelta(JournalEntry e) => e.JournalEntryLines
                .Where(l => l.Account.IsCashEquivalent)
                .Sum(l => l.DebitAmount - l.CreditAmount);

            decimal beginning = entries
                .Where(e => e.EntryDate < from)
                .Sum(CashDelta);

            var buckets = new Dictionary<(string Section, string Label), decimal>();

            foreach (var entry in entries.Where(e => e.EntryDate >= from))
            {
                decimal delta = CashDelta(entry);
                if (Math.Abs(delta) < 0.005m) continue;

                var counterparts = entry.JournalEntryLines
                    .Where(l => !l.Account.IsCashEquivalent)
                    .ToList();

                string section;
                if (counterparts.Any(l => l.Account.Category is AccountCategory.FixedAsset or AccountCategory.OtherAsset))
                    section = "Investing";
                else if (counterparts.Any(l => l.Account.Category == AccountCategory.LongTermLiability
                                            || l.Account.Type == AccountType.Equity))
                    section = "Financing";
                else
                    section = "Operating";

                string label = entry.SourceType switch
                {
                    JournalSourceType.CustomerPayment => "Cash received from customers",
                    JournalSourceType.VendorPayment => "Cash paid to vendors",
                    JournalSourceType.Reversal => "Voided transactions",
                    _ => counterparts
                             .OrderByDescending(l => Math.Abs(l.DebitAmount - l.CreditAmount))
                             .FirstOrDefault()?.Account.Name
                         ?? entry.Description
                };

                buckets[(section, label)] = buckets.GetValueOrDefault((section, label)) + delta;
            }

            var rows = buckets
                .Select(kv => new CashFlowRow
                {
                    Section = kv.Key.Section,
                    Description = kv.Key.Label,
                    Amount = kv.Value
                })
                .OrderBy(r => r.Section == "Operating" ? 0 : r.Section == "Investing" ? 1 : 2)
                .ThenByDescending(r => Math.Abs(r.Amount))
                .ToList();

            decimal netChange = rows.Sum(r => r.Amount);

            return new CashFlowReport
            {
                Rows = rows,
                BeginningCash = beginning,
                NetChange = netChange,
                EndingCash = beginning + netChange
            };
        }
    }
}
