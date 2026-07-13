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
    }
}
