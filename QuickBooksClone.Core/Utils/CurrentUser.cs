using System;
using QuickBooksClone.Core.Models;

namespace QuickBooksClone.Core.Utils
{
    /// <summary>
    /// The signed-in user for this session. Defaults to the Windows user with
    /// Admin rights when no user accounts exist yet (first run / legacy data).
    /// </summary>
    public static class CurrentUser
    {
        public static string Name { get; set; } = Environment.UserName;
        public static UserRole Role { get; set; } = UserRole.Admin;

        public static bool CanManageUsers => Role == UserRole.Admin;
        public static bool CanAccessAccounting => Role is UserRole.Admin or UserRole.Accountant;
    }
}
