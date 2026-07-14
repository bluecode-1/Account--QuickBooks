using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A recurring transaction schedule: clones a source invoice or bill as a
    /// new draft each time it comes due (monthly rent, subscriptions, etc.).
    /// </summary>
    public class RecurringTemplate
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public RecurringDocType DocType { get; set; }

        /// <summary>Id of the invoice or bill used as the template to clone.</summary>
        public int SourceDocumentId { get; set; }

        public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Monthly;
        public DateTime NextRunDate { get; set; } = DateTime.Today;
        public DateTime? EndDate { get; set; }
        public DateTime? LastRunDate { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }

    public enum RecurringDocType
    {
        Invoice,
        Bill
    }

    public enum RecurrenceFrequency
    {
        Weekly,
        Monthly,
        Quarterly,
        Yearly
    }
}
