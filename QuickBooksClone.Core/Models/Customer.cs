using System;
using System.Collections.Generic;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a customer
    /// </summary>
    public class Customer
    {
        public int Id { get; set; }
        public string CustomerNumber { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string ContactName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string ZipCode { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string TaxId { get; set; } = string.Empty;
        public PaymentTerms PaymentTerms { get; set; } = PaymentTerms.Net30;
        public decimal CreditLimit { get; set; }
        public decimal Balance { get; set; }
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Navigation properties
        public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
    }

    public enum PaymentTerms
    {
        DueOnReceipt,
        Net15,
        Net30,
        Net60,
        Net90
    }
}
