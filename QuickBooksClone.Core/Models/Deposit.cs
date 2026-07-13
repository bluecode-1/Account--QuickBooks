using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A bank deposit that groups customer payments held in Undeposited Funds
    /// into a single deposit - matching how the bank statement will show it.
    /// Posts: Dr Bank / Cr Undeposited Funds.
    /// </summary>
    public class Deposit
    {
        public int Id { get; set; }
        public string DepositNumber { get; set; } = string.Empty;
        public DateTime DepositDate { get; set; } = DateTime.Today;
        public int BankAccountId { get; set; }
        public Account BankAccount { get; set; } = null!;
        public string Memo { get; set; } = string.Empty;
        public bool IsVoided { get; set; }
        public DateTime CreatedDate { get; set; } = DateTime.Now;

        public ICollection<DepositLine> Lines { get; set; } = new List<DepositLine>();

        public decimal Total => Lines.Sum(l => l.Amount);
    }

    public class DepositLine
    {
        public int Id { get; set; }
        public int DepositId { get; set; }
        public Deposit Deposit { get; set; } = null!;
        public int PaymentId { get; set; }
        public Payment Payment { get; set; } = null!;
        public decimal Amount { get; set; }
    }
}
