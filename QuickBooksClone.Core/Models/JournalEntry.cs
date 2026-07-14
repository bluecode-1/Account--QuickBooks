using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a journal entry in the general ledger. Every posted transaction
    /// (invoice, bill, payment, manual entry, reversal, closing entry) is represented here.
    /// </summary>
    public class JournalEntry
    {
        public int Id { get; set; }
        public string JournalNumber { get; set; } = string.Empty;
        public DateTime EntryDate { get; set; } = DateTime.Now;
        public string Description { get; set; } = string.Empty;
        public string Reference { get; set; } = string.Empty;
        public bool IsPosted { get; set; }
        public DateTime? PostedDate { get; set; }
        public string Notes { get; set; } = string.Empty;

        /// <summary>What kind of transaction generated this entry.</summary>
        public JournalSourceType SourceType { get; set; } = JournalSourceType.Manual;

        /// <summary>Id of the source document (Invoice.Id, Bill.Id, Payment.Id) when system-generated.</summary>
        public int? SourceId { get; set; }

        /// <summary>When this entry is a reversal, the Id of the entry it reverses.</summary>
        public int? ReversedEntryId { get; set; }

        /// <summary>True once a reversing entry has been created against this entry.</summary>
        public bool IsReversed { get; set; }

        public decimal TotalDebits => JournalEntryLines.Where(l => l.DebitAmount > 0).Sum(l => l.DebitAmount);
        public decimal TotalCredits => JournalEntryLines.Where(l => l.CreditAmount > 0).Sum(l => l.CreditAmount);
        public bool IsBalanced => Math.Abs(TotalDebits - TotalCredits) < 0.01m;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Navigation properties
        public ICollection<JournalEntryLine> JournalEntryLines { get; set; } = new List<JournalEntryLine>();
    }

    public class JournalEntryLine
    {
        public int Id { get; set; }
        public int JournalEntryId { get; set; }
        public JournalEntry JournalEntry { get; set; } = null!;
        public int LineNumber { get; set; }
        public int AccountId { get; set; }
        public Account Account { get; set; } = null!;
        public string Description { get; set; } = string.Empty;
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }

        /// <summary>Optional class/location tag copied from the source document.</summary>
        public int? ClassId { get; set; }

        /// <summary>True once this line has been matched to a bank statement (cleared the bank).</summary>
        public bool IsCleared { get; set; }
        public DateTime? ClearedDate { get; set; }

        /// <summary>The reconciliation session that cleared this line, if any.</summary>
        public int? ReconciliationId { get; set; }
    }

    public enum JournalSourceType
    {
        Manual,
        Invoice,
        Bill,
        CustomerPayment,
        VendorPayment,
        Reversal,
        Closing,
        Deposit,
        Transfer
    }
}
