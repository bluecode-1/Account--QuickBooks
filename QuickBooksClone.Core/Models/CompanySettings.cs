using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Company-wide settings, including the closing date lock.
    /// A single row is expected.
    /// </summary>
    public class CompanySettings
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = "My Company";

        /// <summary>
        /// Books are closed through this date. Transactions dated on or before
        /// this date cannot be created, posted, or voided.
        /// </summary>
        public DateTime? ClosingDate { get; set; }

        public DateTime? LastClosedOn { get; set; }
    }
}
