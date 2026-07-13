using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A completed bank reconciliation: the ledger lines cleared against one
    /// bank statement for one account.
    /// </summary>
    public class Reconciliation
    {
        public int Id { get; set; }
        public int AccountId { get; set; }
        public Account Account { get; set; } = null!;
        public DateTime StatementDate { get; set; }
        public decimal StatementEndingBalance { get; set; }
        public decimal ClearedBalance { get; set; }
        public DateTime ReconciledDate { get; set; } = DateTime.Now;
    }
}
