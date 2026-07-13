using System;
using System.Collections.Generic;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// Represents an account in the Chart of Accounts
    /// </summary>
    public class Account
    {
        public int Id { get; set; }
        public string AccountNumber { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public AccountType Type { get; set; }
        public AccountCategory Category { get; set; }
        public decimal Balance { get; set; }
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// True for cash and cash-equivalent accounts (checking, savings, petty cash).
        /// Used by the Statement of Cash Flows to classify activity.
        /// </summary>
        public bool IsCashEquivalent { get; set; }
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? ModifiedDate { get; set; }

        // Parent-child relationship for sub-accounts
        public int? ParentAccountId { get; set; }
        public Account? ParentAccount { get; set; }
        public ICollection<Account> SubAccounts { get; set; } = new List<Account>();

        // Navigation properties
        public ICollection<JournalEntryLine> JournalEntryLines { get; set; } = new List<JournalEntryLine>();

        public string FullName => ParentAccount != null
            ? $"{ParentAccount.FullName}:{Name}"
            : Name;
    }

    public enum AccountType
    {
        Asset,
        Liability,
        Equity,
        Revenue,
        Expense
    }

    public enum AccountCategory
    {
        // Assets
        CurrentAsset,
        FixedAsset,
        OtherAsset,

        // Liabilities
        CurrentLiability,
        LongTermLiability,

        // Equity
        Equity,

        // Revenue
        Income,
        OtherIncome,

        // Expenses
        CostOfGoodsSold,
        Expense,
        OtherExpense
    }
}
