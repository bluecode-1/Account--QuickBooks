using System.Linq;
using QuickBooksClone.Core.Models;

namespace QuickBooksClone.Core.Utils
{
    /// <summary>
    /// Formats U.S. taxpayer identification numbers:
    ///   EIN -> XX-XXXXXXX
    ///   SSN -> XXX-XX-XXXX
    /// </summary>
    public static class TaxIdFormatter
    {
        public static string Digits(string? raw)
            => new string((raw ?? string.Empty).Where(char.IsDigit).ToArray());

        public static bool IsValid(string? raw) => Digits(raw).Length == 9;

        public static string FormatEin(string? raw)
        {
            var digits = Digits(raw);
            return digits.Length == 9
                ? $"{digits[..2]}-{digits[2..]}"
                : raw ?? string.Empty;
        }

        public static string FormatSsn(string? raw)
        {
            var digits = Digits(raw);
            return digits.Length == 9
                ? $"{digits[..3]}-{digits[3..5]}-{digits[5..]}"
                : raw ?? string.Empty;
        }

        public static string Format(string? raw, TaxIdType type)
            => type == TaxIdType.SSN ? FormatSsn(raw) : FormatEin(raw);
    }
}
