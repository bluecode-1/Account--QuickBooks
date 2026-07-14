using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// An estimate/quote for a customer. Non-posting - it never touches the
    /// ledger. When accepted it can be converted into a draft invoice.
    /// </summary>
    public class Estimate
    {
        public int Id { get; set; }
        public string EstimateNumber { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public Customer Customer { get; set; } = null!;
        public DateTime EstimateDate { get; set; } = DateTime.Today;
        public DateTime ExpirationDate { get; set; } = DateTime.Today.AddDays(30);
        public EstimateStatus Status { get; set; } = EstimateStatus.Draft;
        public string Notes { get; set; } = string.Empty;

        public int? TaxGroupId { get; set; }
        public TaxGroup? TaxGroup { get; set; }
        public decimal TaxRate { get; set; }

        /// <summary>Set when the estimate has been converted into an invoice.</summary>
        public int? ConvertedInvoiceId { get; set; }

        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        public ICollection<EstimateLine> Lines { get; set; } = new List<EstimateLine>();

        public decimal SubTotal => Lines.Sum(l => l.Total);
        public decimal TaxableSubTotal => Lines.Where(l => l.IsTaxable).Sum(l => l.Total);
        public decimal TaxAmount => TaxableSubTotal * TaxRate / 100;
        public decimal Total => SubTotal + TaxAmount;
    }

    public class EstimateLine
    {
        public int Id { get; set; }
        public int EstimateId { get; set; }
        public Estimate Estimate { get; set; } = null!;
        public int LineNumber { get; set; }
        public int? ItemId { get; set; }
        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal Total => Quantity * UnitPrice;
        public int? AccountId { get; set; }
        public bool IsTaxable { get; set; } = true;
    }

    public enum EstimateStatus
    {
        Draft,
        Sent,
        Accepted,
        Rejected,
        Expired,
        Converted
    }
}
