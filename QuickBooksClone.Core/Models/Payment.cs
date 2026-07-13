using System;
using System.Collections.Generic;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a payment received from a customer or made to a vendor.
    /// A single payment can be applied across multiple invoices or bills
    /// via <see cref="PaymentApplication"/> lines.
    /// </summary>
    public class Payment
    {
        public int Id { get; set; }
        public string PaymentNumber { get; set; } = string.Empty;
        public DateTime PaymentDate { get; set; } = DateTime.Now;
        public PaymentType Type { get; set; }
        public decimal Amount { get; set; }
        public PaymentMethod Method { get; set; }
        public string ReferenceNumber { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public bool IsVoided { get; set; }

        /// <summary>Check number assigned when a vendor payment check is printed.</summary>
        public string CheckNumber { get; set; } = string.Empty;

        // Customer payments
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        // Vendor payments
        public int? VendorId { get; set; }
        public Vendor? Vendor { get; set; }

        /// <summary>
        /// For customer payments: the account funds are deposited into (e.g. Cash).
        /// For vendor payments: the account funds are paid from.
        /// </summary>
        public int? DepositToAccountId { get; set; }
        public Account? DepositToAccount { get; set; }

        public ICollection<PaymentApplication> Applications { get; set; } = new List<PaymentApplication>();

        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }
    }

    /// <summary>
    /// Applies a portion of a payment to a specific invoice or bill.
    /// </summary>
    public class PaymentApplication
    {
        public int Id { get; set; }
        public int PaymentId { get; set; }
        public Payment Payment { get; set; } = null!;
        public int? InvoiceId { get; set; }
        public Invoice? Invoice { get; set; }
        public int? BillId { get; set; }
        public Bill? Bill { get; set; }
        public decimal Amount { get; set; }
    }

    public enum PaymentType
    {
        CustomerPayment,
        VendorPayment,
        Other
    }

    public enum PaymentMethod
    {
        Cash,
        Check,
        CreditCard,
        DebitCard,
        BankTransfer,
        Other
    }
}
