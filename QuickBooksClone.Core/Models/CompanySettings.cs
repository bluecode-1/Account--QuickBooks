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

        /// <summary>Company Employer Identification Number, formatted XX-XXXXXXX.</summary>
        public string EIN { get; set; } = string.Empty;

        /// <summary>
        /// First month of the fiscal year (1 = January for calendar-year filers,
        /// e.g. 7 = July for a July-June fiscal year).
        /// </summary>
        public int FiscalYearStartMonth { get; set; } = 1;

        /// <summary>
        /// Books are closed through this date. Transactions dated on or before
        /// this date cannot be created, posted, or voided.
        /// </summary>
        public DateTime? ClosingDate { get; set; }

        public DateTime? LastClosedOn { get; set; }
    }
}
