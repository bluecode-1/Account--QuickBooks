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

        /// <summary>Mailing address shown on printed invoices and statements.</summary>
        public string Address { get; set; } = string.Empty;

        /// <summary>Path to a logo image shown on printed invoices.</summary>
        public string LogoPath { get; set; } = string.Empty;

        /// <summary>True once the first-run company setup wizard has completed.</summary>
        public bool SetupCompleted { get; set; }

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
