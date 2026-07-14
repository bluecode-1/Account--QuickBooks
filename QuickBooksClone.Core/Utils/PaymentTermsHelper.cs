using System;
using QuickBooksClone.Core.Models;

namespace QuickBooksClone.Core.Utils
{
    /// <summary>Turns payment terms into concrete due dates.</summary>
    public static class PaymentTermsHelper
    {
        public static int GetDays(PaymentTerms terms) => terms switch
        {
            PaymentTerms.DueOnReceipt => 0,
            PaymentTerms.Net15 => 15,
            PaymentTerms.Net30 => 30,
            PaymentTerms.Net60 => 60,
            PaymentTerms.Net90 => 90,
            _ => 30
        };

        public static DateTime GetDueDate(DateTime documentDate, PaymentTerms terms)
            => documentDate.Date.AddDays(GetDays(terms));

        public static string GetDisplayName(PaymentTerms terms) => terms switch
        {
            PaymentTerms.DueOnReceipt => "Due on Receipt",
            PaymentTerms.Net15 => "Net 15",
            PaymentTerms.Net30 => "Net 30",
            PaymentTerms.Net60 => "Net 60",
            PaymentTerms.Net90 => "Net 90",
            _ => terms.ToString()
        };
    }
}
