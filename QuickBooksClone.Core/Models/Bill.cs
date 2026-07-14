using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a bill from a vendor
    /// </summary>
    public class Bill
    {
        public int Id { get; set; }
        public string BillNumber { get; set; } = string.Empty;
        public int VendorId { get; set; }
        public Vendor Vendor { get; set; } = null!;
        public DateTime BillDate { get; set; } = DateTime.Now;
        public DateTime DueDate { get; set; }
        public BillStatus Status { get; set; } = BillStatus.Draft;
        public string ReferenceNumber { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public decimal SubTotal => BillLines.Sum(l => l.Total);
        public decimal TaxRate { get; set; }

        /// <summary>Optional class/location tag for segmented reporting.</summary>
        public int? ClassId { get; set; }

        public decimal TaxAmount => SubTotal * TaxRate / 100;
        public decimal Total => SubTotal + TaxAmount;
        public decimal AmountPaid { get; set; }
        public decimal Balance => Total - AmountPaid;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Navigation properties
        public ICollection<BillLine> BillLines { get; set; } = new List<BillLine>();
        public ICollection<PaymentApplication> PaymentApplications { get; set; } = new List<PaymentApplication>();
    }

    public class BillLine
    {
        public int Id { get; set; }
        public int BillId { get; set; }
        public Bill Bill { get; set; } = null!;
        public int LineNumber { get; set; }
        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal Total => Quantity * UnitPrice;
        public int? AccountId { get; set; }
        public Account? Account { get; set; }
    }

    public enum BillStatus
    {
        Draft,
        Open,
        PartiallyPaid,
        Paid,
        Overdue,
        Void
    }
}
