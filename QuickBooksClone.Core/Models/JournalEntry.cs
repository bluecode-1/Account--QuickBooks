using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a manual journal entry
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
    }
}
