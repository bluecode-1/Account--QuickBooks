using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace QuickBooksClone.Data.Services
{
    /// <summary>
    /// Processes recurring transaction templates: each due occurrence clones
    /// the source invoice or bill as a new draft dated on the run date.
    /// Drafts are left for review - nothing posts automatically.
    /// </summary>
    public class RecurringService
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;

        public RecurringService(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;
        }

        private static DateTime Advance(DateTime date, RecurrenceFrequency frequency) => frequency switch
        {
            RecurrenceFrequency.Weekly => date.AddDays(7),
            RecurrenceFrequency.Monthly => date.AddMonths(1),
            RecurrenceFrequency.Quarterly => date.AddMonths(3),
            _ => date.AddYears(1)
        };

        /// <summary>Creates drafts for every due occurrence. Returns how many documents were created.</summary>
        public async Task<int> ProcessDueTemplatesAsync()
        {
            var templates = await _context.RecurringTemplates
                .Where(t => t.IsActive && t.NextRunDate <= DateTime.Today)
                .ToListAsync();

            int created = 0;
            foreach (var template in templates)
            {
                while (template.IsActive && template.NextRunDate <= DateTime.Today)
                {
                    if (template.EndDate.HasValue && template.NextRunDate > template.EndDate.Value)
                    {
                        template.IsActive = false;
                        break;
                    }

                    bool cloned = template.DocType == RecurringDocType.Invoice
                        ? await CloneInvoiceAsync(template.SourceDocumentId, template.NextRunDate)
                        : await CloneBillAsync(template.SourceDocumentId, template.NextRunDate);

                    if (!cloned)
                    {
                        // Source document is gone - stop the schedule
                        template.IsActive = false;
                        break;
                    }

                    created++;
                    template.LastRunDate = template.NextRunDate;
                    template.NextRunDate = Advance(template.NextRunDate, template.Frequency);
                }
            }

            await _context.SaveChangesAsync();
            return created;
        }

        private async Task<bool> CloneInvoiceAsync(int sourceInvoiceId, DateTime runDate)
        {
            var source = await _context.Invoices
                .Include(i => i.InvoiceLines)
                .Include(i => i.Customer)
                .FirstOrDefaultAsync(i => i.Id == sourceInvoiceId);
            if (source == null) return false;

            var clone = new Invoice
            {
                InvoiceNumber = await _postingService.NextInvoiceNumberAsync(),
                CustomerId = source.CustomerId,
                InvoiceDate = runDate,
                DueDate = PaymentTermsHelper.GetDueDate(runDate, source.Customer.PaymentTerms),
                Status = InvoiceStatus.Draft,
                TaxGroupId = source.TaxGroupId,
                TaxRate = source.TaxRate,
                ClassId = source.ClassId,
                Terms = source.Terms,
                Notes = source.Notes
            };

            int lineNo = 1;
            foreach (var line in source.InvoiceLines.OrderBy(l => l.LineNumber))
            {
                clone.InvoiceLines.Add(new InvoiceLine
                {
                    LineNumber = lineNo++,
                    ItemId = line.ItemId,
                    Description = line.Description,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    AccountId = line.AccountId,
                    IsTaxable = line.IsTaxable
                });
            }

            _context.Invoices.Add(clone);
            await _context.SaveChangesAsync();
            return true;
        }

        private async Task<bool> CloneBillAsync(int sourceBillId, DateTime runDate)
        {
            var source = await _context.Bills
                .Include(b => b.BillLines)
                .Include(b => b.Vendor)
                .FirstOrDefaultAsync(b => b.Id == sourceBillId);
            if (source == null) return false;

            var clone = new Bill
            {
                BillNumber = await _postingService.NextBillNumberAsync(),
                VendorId = source.VendorId,
                BillDate = runDate,
                DueDate = PaymentTermsHelper.GetDueDate(runDate, source.Vendor.PaymentTerms),
                Status = BillStatus.Draft,
                TaxRate = source.TaxRate,
                ClassId = source.ClassId,
                ReferenceNumber = source.ReferenceNumber,
                Notes = source.Notes
            };

            int lineNo = 1;
            foreach (var line in source.BillLines.OrderBy(l => l.LineNumber))
            {
                clone.BillLines.Add(new BillLine
                {
                    LineNumber = lineNo++,
                    Description = line.Description,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    AccountId = line.AccountId
                });
            }

            _context.Bills.Add(clone);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
