using System;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Represents license information for the application
    /// </summary>
    public class LicenseInfo
    {
        public string LicenseKey { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime IssueDate { get; set; }
        public DateTime ExpirationDate { get; set; }
        public LicenseType Type { get; set; }
        public int MaxUsers { get; set; }
        public string ProductVersion { get; set; } = "1.0";
        public Guid MachineId { get; set; }

        public bool IsExpired => DateTime.Now > ExpirationDate;
        public bool IsValid => !IsExpired && ExpirationDate > IssueDate;
    }

    public enum LicenseType
    {
        Trial,
        Professional,
        Enterprise
    }
}
