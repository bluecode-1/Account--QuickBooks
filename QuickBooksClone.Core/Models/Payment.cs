using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a payment (received or made)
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

        // For customer payments
        public int? InvoiceId { get; set; }
        public Invoice? Invoice { get; set; }
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        // For vendor payments
        public int? BillId { get; set; }
        public Bill? Bill { get; set; }
        public int? VendorId { get; set; }
        public Vendor? Vendor { get; set; }

        // Account references
        public int? DepositToAccountId { get; set; }
        public Account? DepositToAccount { get; set; }

        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }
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
