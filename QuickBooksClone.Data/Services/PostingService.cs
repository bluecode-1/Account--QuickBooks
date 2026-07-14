using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace QuickBooksClone.Data.Services
{
    /// <summary>
    /// The double-entry posting engine. Every business transaction flows through here
    /// so the general ledger is always the single source of truth:
    ///
    ///   Invoice  -> Dr Accounts Receivable / Cr Income (per line) / Cr Sales Tax Payable
    ///   Bill     -> Dr Expense (per line) + Dr Taxes & Licenses / Cr Accounts Payable
    ///   Receive  -> Dr Deposit-to account / Cr Accounts Receivable
    ///   Pay bill -> Dr Accounts Payable / Cr Payment account
    ///   Void     -> reversing entry (originals are never deleted)
    ///   Close    -> zero out income/expense into Retained Earnings, set closing-date lock
    ///
    /// Account balances are always recalculated from posted journal entry lines.
    /// </summary>
    public class PostingService
    {
        public const string CashNumber = "1000";
        public const string UndepositedFundsNumber = "1050";
        public const string AccountsReceivableNumber = "1200";
        public const string AccountsPayableNumber = "2000";
        public const string SalesTaxPayableNumber = "2100";
        public const string RetainedEarningsNumber = "3900";
        public const string DefaultIncomeNumber = "4000";
        public const string PurchaseTaxExpenseNumber = "6300";
        public const string DefaultExpenseNumber = "6900";

        private readonly AccountingDbContext _context;

        public PostingService(AccountingDbContext context)
        {
            _context = context;
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private async Task<Account> GetAccountAsync(string accountNumber)
        {
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.AccountNumber == accountNumber);
            if (account == null)
                throw new InvalidOperationException($"Required system account {accountNumber} was not found in the Chart of Accounts.");
            return account;
        }

        public async Task<CompanySettings> GetSettingsAsync()
        {
            var settings = await _context.CompanySettings.FirstOrDefaultAsync();
            if (settings == null)
            {
                settings = new CompanySettings();
                _context.CompanySettings.Add(settings);
                await _context.SaveChangesAsync();
            }
            return settings;
        }

        /// <summary>Throws if the date falls in a closed period.</summary>
        public async Task EnsureDateNotLockedAsync(DateTime date)
        {
            var settings = await GetSettingsAsync();
            if (settings.ClosingDate.HasValue && date.Date <= settings.ClosingDate.Value.Date)
                throw new InvalidOperationException(
                    $"The books are closed through {settings.ClosingDate.Value:d}. " +
                    "Transactions dated on or before the closing date cannot be added or changed.");
        }

        public async Task<string> NextJournalNumberAsync()
            => $"JE-{await _context.JournalEntries.CountAsync() + 1:D5}";

        public async Task<string> NextPaymentNumberAsync()
            => $"PMT-{await _context.Payments.CountAsync() + 1:D4}";

        public async Task<string> NextInvoiceNumberAsync()
            => $"INV-{await _context.Invoices.CountAsync() + 1:D4}";

        public async Task<string> NextBillNumberAsync()
            => $"BILL-{await _context.Bills.CountAsync() + 1:D4}";

        // ------------------------------------------------------------------
        // Balance recalculation - balances always derive from the ledger
        // ------------------------------------------------------------------

        /// <summary>
        /// Recomputes every account balance from posted journal entry lines,
        /// and every customer/vendor balance from open documents.
        /// Assets and Expenses carry debit balances; Liabilities, Equity and
        /// Revenue carry credit balances.
        /// </summary>
        public async Task RecalculateBalancesAsync()
        {
            var totals = await _context.JournalEntryLines
                .Where(l => l.JournalEntry.IsPosted)
                .GroupBy(l => l.AccountId)
                .Select(g => new
                {
                    AccountId = g.Key,
                    Debits = g.Sum(x => x.DebitAmount),
                    Credits = g.Sum(x => x.CreditAmount)
                })
                .ToDictionaryAsync(x => x.AccountId);

            var accounts = await _context.Accounts.ToListAsync();
            foreach (var account in accounts)
            {
                decimal debits = 0, credits = 0;
                if (totals.TryGetValue(account.Id, out var t))
                {
                    debits = t.Debits;
                    credits = t.Credits;
                }

                account.Balance = account.Type is AccountType.Asset or AccountType.Expense
                    ? debits - credits
                    : credits - debits;
            }

            // Customer balances = sum of open (posted, non-void) invoice balances
            var invoices = await _context.Invoices.Include(i => i.InvoiceLines).ToListAsync();
            var customers = await _context.Customers.ToListAsync();
            foreach (var customer in customers)
            {
                customer.Balance = invoices
                    .Where(i => i.CustomerId == customer.Id
                             && i.Status != InvoiceStatus.Draft
                             && i.Status != InvoiceStatus.Void)
                    .Sum(i => i.Balance);
            }

            // Vendor balances = sum of open (posted, non-void) bill balances
            var bills = await _context.Bills.Include(b => b.BillLines).ToListAsync();
            var vendors = await _context.Vendors.ToListAsync();
            foreach (var vendor in vendors)
            {
                vendor.Balance = bills
                    .Where(b => b.VendorId == vendor.Id
                             && b.Status != BillStatus.Draft
                             && b.Status != BillStatus.Void)
                    .Sum(b => b.Balance);
            }

            await _context.SaveChangesAsync();
        }

        // ------------------------------------------------------------------
        // Invoice posting
        // ------------------------------------------------------------------

        /// <summary>
        /// Posts a draft invoice to the general ledger:
        /// Dr Accounts Receivable (total) / Cr income account per line / Cr Sales Tax Payable.
        /// </summary>
        public async Task<JournalEntry> PostInvoiceAsync(Invoice invoice)
        {
            if (invoice.Status != InvoiceStatus.Draft)
                throw new InvalidOperationException("Only draft invoices can be posted.");
            if (!invoice.InvoiceLines.Any())
                throw new InvalidOperationException("The invoice has no line items.");
            if (invoice.Total <= 0)
                throw new InvalidOperationException("The invoice total must be greater than zero.");

            await EnsureDateNotLockedAsync(invoice.InvoiceDate);

            if (invoice.Id == 0)
            {
                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();
            }

            var ar = await GetAccountAsync(AccountsReceivableNumber);
            var defaultIncome = await GetAccountAsync(DefaultIncomeNumber);

            var entry = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = invoice.InvoiceDate,
                Description = $"Invoice {invoice.InvoiceNumber}",
                Reference = invoice.InvoiceNumber,
                SourceType = JournalSourceType.Invoice,
                SourceId = invoice.Id,
                IsPosted = true,
                PostedDate = DateTime.Now
            };

            int lineNo = 1;
            entry.JournalEntryLines.Add(new JournalEntryLine
            {
                LineNumber = lineNo++,
                AccountId = ar.Id,
                Description = $"Invoice {invoice.InvoiceNumber}",
                DebitAmount = invoice.Total
            });

            foreach (var line in invoice.InvoiceLines.Where(l => l.Total != 0))
            {
                entry.JournalEntryLines.Add(new JournalEntryLine
                {
                    LineNumber = lineNo++,
                    AccountId = line.AccountId ?? defaultIncome.Id,
                    Description = line.Description,
                    CreditAmount = line.Total,
                    ClassId = invoice.ClassId
                });
            }

            if (invoice.TaxAmount > 0)
            {
                var taxPayable = await GetAccountAsync(SalesTaxPayableNumber);
                entry.JournalEntryLines.Add(new JournalEntryLine
                {
                    LineNumber = lineNo,
                    AccountId = taxPayable.Id,
                    Description = $"Sales tax on invoice {invoice.InvoiceNumber}",
                    CreditAmount = invoice.TaxAmount
                });
            }

            _context.JournalEntries.Add(entry);
            invoice.Status = InvoiceStatus.Sent;
            invoice.ModifiedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return entry;
        }

        // ------------------------------------------------------------------
        // Bill posting
        // ------------------------------------------------------------------

        /// <summary>
        /// Posts a draft bill to the general ledger:
        /// Dr expense account per line + Dr Taxes &amp; Licenses (tax) / Cr Accounts Payable (total).
        /// </summary>
        public async Task<JournalEntry> PostBillAsync(Bill bill)
        {
            if (bill.Status != BillStatus.Draft)
                throw new InvalidOperationException("Only draft bills can be posted.");
            if (!bill.BillLines.Any())
                throw new InvalidOperationException("The bill has no line items.");
            if (bill.Total <= 0)
                throw new InvalidOperationException("The bill total must be greater than zero.");

            await EnsureDateNotLockedAsync(bill.BillDate);

            if (bill.Id == 0)
            {
                _context.Bills.Add(bill);
                await _context.SaveChangesAsync();
            }

            var ap = await GetAccountAsync(AccountsPayableNumber);
            var defaultExpense = await GetAccountAsync(DefaultExpenseNumber);

            var entry = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = bill.BillDate,
                Description = $"Bill {bill.BillNumber}",
                Reference = string.IsNullOrWhiteSpace(bill.ReferenceNumber) ? bill.BillNumber : bill.ReferenceNumber,
                SourceType = JournalSourceType.Bill,
                SourceId = bill.Id,
                IsPosted = true,
                PostedDate = DateTime.Now
            };

            int lineNo = 1;
            foreach (var line in bill.BillLines.Where(l => l.Total != 0))
            {
                entry.JournalEntryLines.Add(new JournalEntryLine
                {
                    LineNumber = lineNo++,
                    AccountId = line.AccountId ?? defaultExpense.Id,
                    Description = line.Description,
                    DebitAmount = line.Total,
                    ClassId = bill.ClassId
                });
            }

            if (bill.TaxAmount > 0)
            {
                var taxExpense = await GetAccountAsync(PurchaseTaxExpenseNumber);
                entry.JournalEntryLines.Add(new JournalEntryLine
                {
                    LineNumber = lineNo++,
                    AccountId = taxExpense.Id,
                    Description = $"Tax on bill {bill.BillNumber}",
                    DebitAmount = bill.TaxAmount
                });
            }

            entry.JournalEntryLines.Add(new JournalEntryLine
            {
                LineNumber = lineNo,
                AccountId = ap.Id,
                Description = $"Bill {bill.BillNumber}",
                CreditAmount = bill.Total
            });

            _context.JournalEntries.Add(entry);
            bill.Status = BillStatus.Open;
            bill.ModifiedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return entry;
        }

        // ------------------------------------------------------------------
        // Receive customer payments
        // ------------------------------------------------------------------

        /// <summary>
        /// Records a customer payment applied across one or more open invoices,
        /// then posts: Dr Deposit-to account / Cr Accounts Receivable.
        /// </summary>
        public async Task<Payment> ReceiveCustomerPaymentAsync(
            int customerId,
            DateTime paymentDate,
            PaymentMethod method,
            int depositToAccountId,
            string referenceNumber,
            IReadOnlyList<(int InvoiceId, decimal Amount)> applications)
        {
            if (applications == null || applications.Count == 0 || applications.All(a => a.Amount <= 0))
                throw new InvalidOperationException("Enter an amount to apply to at least one invoice.");

            await EnsureDateNotLockedAsync(paymentDate);

            var payment = new Payment
            {
                PaymentNumber = await NextPaymentNumberAsync(),
                PaymentDate = paymentDate,
                Type = PaymentType.CustomerPayment,
                Method = method,
                CustomerId = customerId,
                DepositToAccountId = depositToAccountId,
                ReferenceNumber = referenceNumber ?? string.Empty
            };

            decimal total = 0;
            foreach (var (invoiceId, amount) in applications.Where(a => a.Amount > 0))
            {
                var invoice = await _context.Invoices
                    .Include(i => i.InvoiceLines)
                    .FirstAsync(i => i.Id == invoiceId);

                if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Void)
                    throw new InvalidOperationException($"Invoice {invoice.InvoiceNumber} is not open for payment.");
                if (amount - invoice.Balance > 0.005m)
                    throw new InvalidOperationException(
                        $"Amount applied to invoice {invoice.InvoiceNumber} ({amount:C}) exceeds its open balance ({invoice.Balance:C}).");

                invoice.AmountPaid += amount;
                invoice.Status = invoice.Balance <= 0.005m ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
                invoice.ModifiedDate = DateTime.Now;

                payment.Applications.Add(new PaymentApplication { InvoiceId = invoiceId, Amount = amount });
                total += amount;
            }

            payment.Amount = total;
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            var ar = await GetAccountAsync(AccountsReceivableNumber);
            var entry = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = paymentDate,
                Description = $"Customer payment {payment.PaymentNumber}",
                Reference = payment.PaymentNumber,
                SourceType = JournalSourceType.CustomerPayment,
                SourceId = payment.Id,
                IsPosted = true,
                PostedDate = DateTime.Now,
                JournalEntryLines =
                {
                    new JournalEntryLine
                    {
                        LineNumber = 1,
                        AccountId = depositToAccountId,
                        Description = $"Payment {payment.PaymentNumber} received",
                        DebitAmount = total
                    },
                    new JournalEntryLine
                    {
                        LineNumber = 2,
                        AccountId = ar.Id,
                        Description = $"Payment {payment.PaymentNumber} applied to invoices",
                        CreditAmount = total
                    }
                }
            };

            _context.JournalEntries.Add(entry);
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return payment;
        }

        // ------------------------------------------------------------------
        // Pay vendor bills
        // ------------------------------------------------------------------

        /// <summary>
        /// Records a payment to a vendor applied across one or more open bills,
        /// then posts: Dr Accounts Payable / Cr Payment account.
        /// </summary>
        public async Task<Payment> PayVendorBillsAsync(
            int vendorId,
            DateTime paymentDate,
            PaymentMethod method,
            int paymentAccountId,
            string referenceNumber,
            IReadOnlyList<(int BillId, decimal Amount)> applications)
        {
            if (applications == null || applications.Count == 0 || applications.All(a => a.Amount <= 0))
                throw new InvalidOperationException("Enter an amount to pay on at least one bill.");

            await EnsureDateNotLockedAsync(paymentDate);

            var payment = new Payment
            {
                PaymentNumber = await NextPaymentNumberAsync(),
                PaymentDate = paymentDate,
                Type = PaymentType.VendorPayment,
                Method = method,
                VendorId = vendorId,
                DepositToAccountId = paymentAccountId,
                ReferenceNumber = referenceNumber ?? string.Empty
            };

            decimal total = 0;
            foreach (var (billId, amount) in applications.Where(a => a.Amount > 0))
            {
                var bill = await _context.Bills
                    .Include(b => b.BillLines)
                    .FirstAsync(b => b.Id == billId);

                if (bill.Status is BillStatus.Draft or BillStatus.Void)
                    throw new InvalidOperationException($"Bill {bill.BillNumber} is not open for payment.");
                if (amount - bill.Balance > 0.005m)
                    throw new InvalidOperationException(
                        $"Amount applied to bill {bill.BillNumber} ({amount:C}) exceeds its open balance ({bill.Balance:C}).");

                bill.AmountPaid += amount;
                bill.Status = bill.Balance <= 0.005m ? BillStatus.Paid : BillStatus.PartiallyPaid;
                bill.ModifiedDate = DateTime.Now;

                payment.Applications.Add(new PaymentApplication { BillId = billId, Amount = amount });
                total += amount;
            }

            payment.Amount = total;
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            var ap = await GetAccountAsync(AccountsPayableNumber);
            var entry = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = paymentDate,
                Description = $"Vendor payment {payment.PaymentNumber}",
                Reference = payment.PaymentNumber,
                SourceType = JournalSourceType.VendorPayment,
                SourceId = payment.Id,
                IsPosted = true,
                PostedDate = DateTime.Now,
                JournalEntryLines =
                {
                    new JournalEntryLine
                    {
                        LineNumber = 1,
                        AccountId = ap.Id,
                        Description = $"Payment {payment.PaymentNumber} applied to bills",
                        DebitAmount = total
                    },
                    new JournalEntryLine
                    {
                        LineNumber = 2,
                        AccountId = paymentAccountId,
                        Description = $"Payment {payment.PaymentNumber} issued",
                        CreditAmount = total
                    }
                }
            };

            _context.JournalEntries.Add(entry);
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return payment;
        }

        // ------------------------------------------------------------------
        // Manual journal entries
        // ------------------------------------------------------------------

        /// <summary>
        /// Validates and posts a manual journal entry. The entry must have at
        /// least two lines and total debits must equal total credits.
        /// </summary>
        public async Task PostManualEntryAsync(JournalEntry entry)
        {
            if (entry.IsPosted)
                throw new InvalidOperationException("This journal entry is already posted.");

            var effectiveLines = entry.JournalEntryLines
                .Where(l => l.DebitAmount != 0 || l.CreditAmount != 0)
                .ToList();

            if (effectiveLines.Count < 2)
                throw new InvalidOperationException("A journal entry needs at least two lines.");
            if (effectiveLines.Any(l => l.DebitAmount < 0 || l.CreditAmount < 0))
                throw new InvalidOperationException("Debit and credit amounts cannot be negative.");
            if (effectiveLines.Any(l => l.DebitAmount > 0 && l.CreditAmount > 0))
                throw new InvalidOperationException("A line cannot have both a debit and a credit amount.");
            if (!entry.IsBalanced)
                throw new InvalidOperationException(
                    $"The entry is out of balance: debits {entry.TotalDebits:C} vs credits {entry.TotalCredits:C}.");

            await EnsureDateNotLockedAsync(entry.EntryDate);

            if (string.IsNullOrWhiteSpace(entry.JournalNumber))
                entry.JournalNumber = await NextJournalNumberAsync();

            entry.IsPosted = true;
            entry.PostedDate = DateTime.Now;
            entry.ModifiedDate = DateTime.Now;

            if (entry.Id == 0)
                _context.JournalEntries.Add(entry);

            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
        }

        // ------------------------------------------------------------------
        // Voids - posted transactions are never deleted, they are reversed
        // ------------------------------------------------------------------

        /// <summary>
        /// Creates a posted reversing entry (debits and credits swapped) for the
        /// given entry, dated today so closed periods stay untouched.
        /// </summary>
        public async Task<JournalEntry> CreateReversingEntryAsync(JournalEntry original, string reason)
        {
            if (!original.IsPosted)
                throw new InvalidOperationException("Only posted entries can be reversed.");
            if (original.IsReversed)
                throw new InvalidOperationException($"Entry {original.JournalNumber} has already been reversed.");

            var reversalDate = DateTime.Today;
            var settings = await GetSettingsAsync();
            if (settings.ClosingDate.HasValue && reversalDate <= settings.ClosingDate.Value.Date)
                reversalDate = settings.ClosingDate.Value.Date.AddDays(1);

            var reversal = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = reversalDate,
                Description = $"Reversal of {original.JournalNumber}: {reason}",
                Reference = original.Reference,
                SourceType = JournalSourceType.Reversal,
                SourceId = original.Id,
                ReversedEntryId = original.Id,
                IsPosted = true,
                PostedDate = DateTime.Now
            };

            int lineNo = 1;
            foreach (var line in original.JournalEntryLines.OrderBy(l => l.LineNumber))
            {
                reversal.JournalEntryLines.Add(new JournalEntryLine
                {
                    LineNumber = lineNo++,
                    AccountId = line.AccountId,
                    Description = line.Description,
                    DebitAmount = line.CreditAmount,
                    CreditAmount = line.DebitAmount
                });
            }

            original.IsReversed = true;
            _context.JournalEntries.Add(reversal);
            await _context.SaveChangesAsync();
            return reversal;
        }

        private async Task ReverseEntriesForSourceAsync(JournalSourceType sourceType, int sourceId, string reason)
        {
            var entries = await _context.JournalEntries
                .Include(e => e.JournalEntryLines)
                .Where(e => e.SourceType == sourceType && e.SourceId == sourceId && e.IsPosted && !e.IsReversed)
                .ToListAsync();

            foreach (var entry in entries)
                await CreateReversingEntryAsync(entry, reason);
        }

        /// <summary>Voids a posted invoice by reversing its ledger entries. Payments must be voided first.</summary>
        public async Task VoidInvoiceAsync(Invoice invoice, string reason)
        {
            if (invoice.Status == InvoiceStatus.Void)
                throw new InvalidOperationException("This invoice is already void.");
            if (invoice.Status == InvoiceStatus.Draft)
                throw new InvalidOperationException("Draft invoices are not posted; delete the draft instead.");
            if (invoice.AmountPaid != 0)
                throw new InvalidOperationException("Void the payments applied to this invoice before voiding it.");

            await ReverseEntriesForSourceAsync(JournalSourceType.Invoice, invoice.Id, reason);
            invoice.Status = InvoiceStatus.Void;
            invoice.ModifiedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
        }

        /// <summary>Voids a posted bill by reversing its ledger entries. Payments must be voided first.</summary>
        public async Task VoidBillAsync(Bill bill, string reason)
        {
            if (bill.Status == BillStatus.Void)
                throw new InvalidOperationException("This bill is already void.");
            if (bill.Status == BillStatus.Draft)
                throw new InvalidOperationException("Draft bills are not posted; delete the draft instead.");
            if (bill.AmountPaid != 0)
                throw new InvalidOperationException("Void the payments applied to this bill before voiding it.");

            await ReverseEntriesForSourceAsync(JournalSourceType.Bill, bill.Id, reason);
            bill.Status = BillStatus.Void;
            bill.ModifiedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
        }

        /// <summary>
        /// Voids a payment: reverses its ledger entry and un-applies it from the
        /// invoices/bills it was applied to, restoring their open balances.
        /// </summary>
        public async Task VoidPaymentAsync(Payment payment, string reason)
        {
            if (payment.IsVoided)
                throw new InvalidOperationException("This payment is already void.");

            await _context.Entry(payment).Collection(p => p.Applications).LoadAsync();

            foreach (var application in payment.Applications)
            {
                if (application.InvoiceId.HasValue)
                {
                    var invoice = await _context.Invoices
                        .Include(i => i.InvoiceLines)
                        .FirstAsync(i => i.Id == application.InvoiceId.Value);
                    invoice.AmountPaid -= application.Amount;
                    if (invoice.Status != InvoiceStatus.Void)
                        invoice.Status = invoice.AmountPaid <= 0.005m ? InvoiceStatus.Sent : InvoiceStatus.PartiallyPaid;
                    invoice.ModifiedDate = DateTime.Now;
                }
                else if (application.BillId.HasValue)
                {
                    var bill = await _context.Bills
                        .Include(b => b.BillLines)
                        .FirstAsync(b => b.Id == application.BillId.Value);
                    bill.AmountPaid -= application.Amount;
                    if (bill.Status != BillStatus.Void)
                        bill.Status = bill.AmountPaid <= 0.005m ? BillStatus.Open : BillStatus.PartiallyPaid;
                    bill.ModifiedDate = DateTime.Now;
                }
            }

            var sourceType = payment.Type == PaymentType.CustomerPayment
                ? JournalSourceType.CustomerPayment
                : JournalSourceType.VendorPayment;
            await ReverseEntriesForSourceAsync(sourceType, payment.Id, reason);

            payment.IsVoided = true;
            payment.ModifiedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
        }

        /// <summary>Voids a posted manual journal entry by reversing it.</summary>
        public async Task VoidManualEntryAsync(JournalEntry entry, string reason)
        {
            if (entry.SourceType != JournalSourceType.Manual)
                throw new InvalidOperationException(
                    "This entry was generated by a transaction. Void the source transaction instead.");
            if (!entry.IsPosted)
                throw new InvalidOperationException("Draft entries are not posted; delete the draft instead.");

            await CreateReversingEntryAsync(entry, reason);
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
        }

        // ------------------------------------------------------------------
        // Bank deposits (Undeposited Funds -> Bank)
        // ------------------------------------------------------------------

        public async Task<string> NextDepositNumberAsync()
            => $"DEP-{await _context.Deposits.CountAsync() + 1:D4}";

        /// <summary>
        /// Groups customer payments held in Undeposited Funds into one bank
        /// deposit and posts: Dr Bank / Cr Undeposited Funds.
        /// </summary>
        public async Task<Deposit> CreateDepositAsync(int bankAccountId, DateTime depositDate,
            string memo, IReadOnlyList<int> paymentIds)
        {
            if (paymentIds == null || paymentIds.Count == 0)
                throw new InvalidOperationException("Select at least one payment to deposit.");

            await EnsureDateNotLockedAsync(depositDate);

            var undepositedFunds = await GetAccountAsync(UndepositedFundsNumber);
            if (bankAccountId == undepositedFunds.Id)
                throw new InvalidOperationException("Choose a bank account other than Undeposited Funds.");

            var deposit = new Deposit
            {
                DepositNumber = await NextDepositNumberAsync(),
                DepositDate = depositDate,
                BankAccountId = bankAccountId,
                Memo = memo ?? string.Empty
            };

            foreach (int paymentId in paymentIds)
            {
                var payment = await _context.Payments.FirstAsync(p => p.Id == paymentId);
                if (payment.IsVoided)
                    throw new InvalidOperationException($"Payment {payment.PaymentNumber} is void.");

                bool alreadyDeposited = await _context.DepositLines
                    .AnyAsync(l => l.PaymentId == paymentId && !l.Deposit.IsVoided);
                if (alreadyDeposited)
                    throw new InvalidOperationException($"Payment {payment.PaymentNumber} is already deposited.");

                deposit.Lines.Add(new DepositLine { PaymentId = paymentId, Amount = payment.Amount });
            }

            _context.Deposits.Add(deposit);
            await _context.SaveChangesAsync();

            var entry = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = depositDate,
                Description = $"Deposit {deposit.DepositNumber}",
                Reference = deposit.DepositNumber,
                SourceType = JournalSourceType.Deposit,
                SourceId = deposit.Id,
                IsPosted = true,
                PostedDate = DateTime.Now,
                JournalEntryLines =
                {
                    new JournalEntryLine
                    {
                        LineNumber = 1,
                        AccountId = bankAccountId,
                        Description = $"Deposit {deposit.DepositNumber}",
                        DebitAmount = deposit.Total
                    },
                    new JournalEntryLine
                    {
                        LineNumber = 2,
                        AccountId = undepositedFunds.Id,
                        Description = $"Deposit {deposit.DepositNumber} from Undeposited Funds",
                        CreditAmount = deposit.Total
                    }
                }
            };

            _context.JournalEntries.Add(entry);
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return deposit;
        }

        /// <summary>Voids a deposit: reverses its ledger entry so the payments return to Undeposited Funds.</summary>
        public async Task VoidDepositAsync(Deposit deposit, string reason)
        {
            if (deposit.IsVoided)
                throw new InvalidOperationException("This deposit is already void.");

            await ReverseEntriesForSourceAsync(JournalSourceType.Deposit, deposit.Id, reason);
            deposit.IsVoided = true;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
        }

        // ------------------------------------------------------------------
        // Transfers between accounts
        // ------------------------------------------------------------------

        /// <summary>Records a funds transfer: Dr To-account / Cr From-account.</summary>
        public async Task<JournalEntry> CreateTransferAsync(int fromAccountId, int toAccountId,
            DateTime transferDate, decimal amount, string memo)
        {
            if (fromAccountId == toAccountId)
                throw new InvalidOperationException("Choose two different accounts.");
            if (amount <= 0)
                throw new InvalidOperationException("The transfer amount must be greater than zero.");

            await EnsureDateNotLockedAsync(transferDate);

            var fromAccount = await _context.Accounts.FirstAsync(a => a.Id == fromAccountId);
            var toAccount = await _context.Accounts.FirstAsync(a => a.Id == toAccountId);

            var entry = new JournalEntry
            {
                JournalNumber = await NextJournalNumberAsync(),
                EntryDate = transferDate,
                Description = string.IsNullOrWhiteSpace(memo)
                    ? $"Transfer from {fromAccount.Name} to {toAccount.Name}"
                    : memo,
                SourceType = JournalSourceType.Transfer,
                IsPosted = true,
                PostedDate = DateTime.Now,
                JournalEntryLines =
                {
                    new JournalEntryLine
                    {
                        LineNumber = 1,
                        AccountId = toAccountId,
                        Description = $"Transfer in from {fromAccount.Name}",
                        DebitAmount = amount
                    },
                    new JournalEntryLine
                    {
                        LineNumber = 2,
                        AccountId = fromAccountId,
                        Description = $"Transfer out to {toAccount.Name}",
                        CreditAmount = amount
                    }
                }
            };

            _context.JournalEntries.Add(entry);
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return entry;
        }

        // ------------------------------------------------------------------
        // Closing the books
        // ------------------------------------------------------------------

        /// <summary>
        /// Returns total revenue, total expenses and net income from posted
        /// entries dated on or before <paramref name="asOfDate"/> (net of any
        /// prior closing entries, i.e. the amount still open to close).
        /// </summary>
        public async Task<(decimal Revenue, decimal Expenses, decimal NetIncome)> GetNetIncomePreviewAsync(DateTime asOfDate)
        {
            var cutoff = asOfDate.Date.AddDays(1);

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Where(l => l.JournalEntry.IsPosted && l.JournalEntry.EntryDate < cutoff)
                .ToListAsync();

            decimal revenue = lines
                .Where(l => l.Account.Type == AccountType.Revenue)
                .Sum(l => l.CreditAmount - l.DebitAmount);

            decimal expenses = lines
                .Where(l => l.Account.Type == AccountType.Expense)
                .Sum(l => l.DebitAmount - l.CreditAmount);

            return (revenue, expenses, revenue - expenses);
        }

        /// <summary>
        /// Closes the books through <paramref name="closingDate"/>: zeroes every
        /// revenue and expense account into Retained Earnings with a closing entry,
        /// then locks the period so nothing dated on or before the closing date
        /// can be added or changed.
        /// </summary>
        public async Task<JournalEntry?> CloseBooksAsync(DateTime closingDate)
        {
            var settings = await GetSettingsAsync();
            if (settings.ClosingDate.HasValue && closingDate.Date <= settings.ClosingDate.Value.Date)
                throw new InvalidOperationException(
                    $"The books are already closed through {settings.ClosingDate.Value:d}. Choose a later closing date.");
            if (closingDate.Date > DateTime.Today)
                throw new InvalidOperationException("The closing date cannot be in the future.");

            var cutoff = closingDate.Date.AddDays(1);
            var retainedEarnings = await GetAccountAsync(RetainedEarningsNumber);

            var lines = await _context.JournalEntryLines
                .Include(l => l.Account)
                .Where(l => l.JournalEntry.IsPosted && l.JournalEntry.EntryDate < cutoff)
                .ToListAsync();

            var perAccount = lines
                .Where(l => l.Account.Type is AccountType.Revenue or AccountType.Expense)
                .GroupBy(l => l.Account)
                .Select(g => new
                {
                    Account = g.Key,
                    // Open balance still to close (prior closing entries are included in the sum)
                    Net = g.Key.Type == AccountType.Revenue
                        ? g.Sum(l => l.CreditAmount - l.DebitAmount)
                        : g.Sum(l => l.DebitAmount - l.CreditAmount)
                })
                .Where(x => Math.Abs(x.Net) >= 0.005m)
                .OrderBy(x => x.Account.AccountNumber)
                .ToList();

            JournalEntry? entry = null;
            if (perAccount.Count > 0)
            {
                entry = new JournalEntry
                {
                    JournalNumber = await NextJournalNumberAsync(),
                    EntryDate = closingDate.Date,
                    Description = $"Closing entry for period ending {closingDate:d}",
                    SourceType = JournalSourceType.Closing,
                    IsPosted = true,
                    PostedDate = DateTime.Now
                };

                int lineNo = 1;
                decimal netIncome = 0;
                foreach (var item in perAccount)
                {
                    var line = new JournalEntryLine
                    {
                        LineNumber = lineNo++,
                        AccountId = item.Account.Id,
                        Description = $"Close {item.Account.Name}"
                    };

                    if (item.Account.Type == AccountType.Revenue)
                    {
                        // Zero a credit-balance account with a debit (or credit if negative)
                        if (item.Net > 0) line.DebitAmount = item.Net;
                        else line.CreditAmount = -item.Net;
                        netIncome += item.Net;
                    }
                    else
                    {
                        // Zero a debit-balance account with a credit (or debit if negative)
                        if (item.Net > 0) line.CreditAmount = item.Net;
                        else line.DebitAmount = -item.Net;
                        netIncome -= item.Net;
                    }

                    entry.JournalEntryLines.Add(line);
                }

                if (Math.Abs(netIncome) >= 0.005m)
                {
                    entry.JournalEntryLines.Add(new JournalEntryLine
                    {
                        LineNumber = lineNo,
                        AccountId = retainedEarnings.Id,
                        Description = "Net income to Retained Earnings",
                        CreditAmount = netIncome > 0 ? netIncome : 0,
                        DebitAmount = netIncome < 0 ? -netIncome : 0
                    });
                }

                _context.JournalEntries.Add(entry);
            }

            settings.ClosingDate = closingDate.Date;
            settings.LastClosedOn = DateTime.Now;
            await _context.SaveChangesAsync();
            await RecalculateBalancesAsync();
            return entry;
        }
    }
}
