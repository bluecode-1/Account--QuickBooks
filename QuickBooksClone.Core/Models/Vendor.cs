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

        /// <summary>Whether TaxId is an EIN (XX-XXXXXXX) or SSN (XXX-XX-XXXX).</summary>
        public TaxIdType TaxIdType { get; set; } = TaxIdType.EIN;

        /// <summary>True for independent contractors and other vendors who must receive a Form 1099.</summary>
        public bool Is1099Vendor { get; set; }

        /// <summary>Which 1099 form this vendor's payments are reported on.</summary>
        public Form1099Type Form1099Type { get; set; } = Form1099Type.None;

        /// <summary>True once a signed Form W-9 has been collected from this vendor.</summary>
        public bool W9OnFile { get; set; }

        public PaymentTerms PaymentTerms { get; set; } = PaymentTerms.Net30;
        public decimal Balance { get; set; }
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Navigation properties
        public ICollection<Bill> Bills { get; set; } = new List<Bill>();
    }

    public enum TaxIdType
    {
        EIN,
        SSN
    }

    public enum Form1099Type
    {
        None,
        NEC,    // 1099-NEC: Nonemployee Compensation
        MISC    // 1099-MISC: Miscellaneous Information
    }
}
