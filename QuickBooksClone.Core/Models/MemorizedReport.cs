using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A saved report configuration: which tab, date range, and options,
    /// re-runnable with one click.
    /// </summary>
    public class MemorizedReport
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int TabIndex { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Basis { get; set; }              // ReportBasis
        public int Granularity { get; set; }        // PnLPeriodGranularity
        public int Ten99Year { get; set; }
        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }
}
