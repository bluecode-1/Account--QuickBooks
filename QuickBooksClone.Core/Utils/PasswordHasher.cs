using System;
using System.Security.Cryptography;
using System.Text;

namespace QuickBooksClone.Core.Utils
{
    /// <summary>Salted SHA-256 password hashing, stored as "salt:hash".</summary>
    public static class PasswordHasher
    {
        public static string Hash(string password)
        {
            byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
            string salt = Convert.ToHexString(saltBytes);
            return $"{salt}:{ComputeHash(salt, password)}";
        }

        public static bool Verify(string password, string stored)
        {
            var parts = stored.Split(':', 2);
            if (parts.Length != 2) return false;
            return string.Equals(ComputeHash(parts[0], password), parts[1], StringComparison.OrdinalIgnoreCase);
        }

        private static string ComputeHash(string salt, string password)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{salt}|{password}"));
            return Convert.ToHexString(bytes);
        }
    }
}
