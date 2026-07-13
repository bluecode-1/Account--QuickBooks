using System;

namespace QuickBooksClone.Core.Utils
{
    /// <summary>
    /// Converts dollar amounts to the written form used on U.S. checks,
    /// e.g. 1234.56 -> "One Thousand Two Hundred Thirty-Four and 56/100 Dollars".
    /// </summary>
    public static class NumberToWords
    {
        private static readonly string[] Ones =
        {
            "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
            "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
            "Seventeen", "Eighteen", "Nineteen"
        };

        private static readonly string[] Tens =
        {
            "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"
        };

        private static readonly (long Value, string Name)[] Scales =
        {
            (1_000_000_000_000L, "Trillion"),
            (1_000_000_000L, "Billion"),
            (1_000_000L, "Million"),
            (1_000L, "Thousand")
        };

        public static string MoneyToWords(decimal amount)
        {
            if (amount < 0)
                return "VOID";

            long dollars = (long)Math.Floor(amount);
            int cents = (int)Math.Round((amount - dollars) * 100);
            if (cents == 100)
            {
                dollars++;
                cents = 0;
            }

            string words = dollars == 0 ? "Zero" : ToWords(dollars);
            return $"{words} and {cents:00}/100 Dollars";
        }

        private static string ToWords(long number)
        {
            var parts = new System.Collections.Generic.List<string>();

            foreach (var (value, name) in Scales)
            {
                if (number >= value)
                {
                    parts.Add($"{ToWords(number / value)} {name}");
                    number %= value;
                }
            }

            if (number >= 100)
            {
                parts.Add($"{Ones[number / 100]} Hundred");
                number %= 100;
            }

            if (number >= 20)
            {
                string tens = Tens[number / 10];
                int remainder = (int)(number % 10);
                parts.Add(remainder > 0 ? $"{tens}-{Ones[remainder]}" : tens);
            }
            else if (number > 0)
            {
                parts.Add(Ones[number]);
            }

            return string.Join(" ", parts);
        }
    }
}
