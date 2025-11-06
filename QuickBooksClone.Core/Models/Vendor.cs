using System;
using System.Collections.Generic;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents a vendor/supplier
    /// </summary>
    public class Vendor
    {
        public int Id { get; set; }
        public string VendorNumber { get; set; } = string.Empty;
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
        public decimal Balance { get; set; }
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Navigation properties
        public ICollection<Bill> Bills { get; set; } = new List<Bill>();
    }
}
