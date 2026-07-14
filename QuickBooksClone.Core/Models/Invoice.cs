using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a customer invoice
    /// </summary>
    public class Invoice
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public Customer Customer { get; set; } = null!;
        public DateTime InvoiceDate { get; set; } = DateTime.Now;
        public DateTime DueDate { get; set; }
        public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
        public string Terms { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public decimal SubTotal => InvoiceLines.Sum(l => l.Total);

        /// <summary>The sales tax group (combined jurisdiction rates) applied to this invoice.</summary>
        public int? TaxGroupId { get; set; }
        public TaxGroup? TaxGroup { get; set; }

        /// <summary>Snapshot of the combined tax rate (%) at the time the invoice was written.</summary>
        public decimal TaxRate { get; set; }

        /// <summary>Optional class/location tag for segmented reporting.</summary>
        public int? ClassId { get; set; }

        /// <summary>Only lines marked taxable are subject to sales tax.</summary>
        public decimal TaxableSubTotal => InvoiceLines.Where(l => l.IsTaxable).Sum(l => l.Total);
        public decimal TaxAmount => TaxableSubTotal * TaxRate / 100;
        public decimal Total => SubTotal + TaxAmount;
        public decimal AmountPaid { get; set; }
        public decimal Balance => Total - AmountPaid;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Navigation properties
        public ICollection<InvoiceLine> InvoiceLines { get; set; } = new List<InvoiceLine>();
        public ICollection<PaymentApplication> PaymentApplications { get; set; } = new List<PaymentApplication>();
    }

    public class InvoiceLine
    {
        public int Id { get; set; }
        public int InvoiceId { get; set; }
        public Invoice Invoice { get; set; } = null!;
        public int LineNumber { get; set; }

        /// <summary>Optional product/service item this line was filled from.</summary>
        public int? ItemId { get; set; }

        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal Total => Quantity * UnitPrice;
        public int? AccountId { get; set; }
        public Account? Account { get; set; }

        /// <summary>False for non-taxable items or services (exempt from sales tax).</summary>
        public bool IsTaxable { get; set; } = true;
    }

    public enum InvoiceStatus
    {
        Draft,
        Sent,
        PartiallyPaid,
        Paid,
        Overdue,
        Void
    }
}
