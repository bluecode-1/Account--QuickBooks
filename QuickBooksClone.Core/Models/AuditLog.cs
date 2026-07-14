using System;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// One audit trail entry: who changed what and when. Written automatically
    /// by the DbContext on every save.
    /// </summary>
    public class AuditLog
    {
        public int Id { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string UserName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;       // Added / Modified / Deleted
        public string EntityType { get; set; } = string.Empty;   // Invoice, Payment, ...
        public string EntityKey { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;      // changed columns, etc.
    }
}
