using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>An application user account with a role-based permission level.</summary>
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>Salted SHA-256, stored as "salt:hash".</summary>
        public string PasswordHash { get; set; } = string.Empty;

        public UserRole Role { get; set; } = UserRole.Sales;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public DateTime? LastLoginDate { get; set; }
    }

    public enum UserRole
    {
        /// <summary>Sales screens only: customers, items, estimates, invoices.</summary>
        Sales,
        /// <summary>Everything except user management.</summary>
        Accountant,
        /// <summary>Full access including user management.</summary>
        Admin
    }
}
