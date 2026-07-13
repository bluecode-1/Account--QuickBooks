using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace QuickBooksClone.Data.Services
{
    /// <summary>A transaction parsed from a bank file (OFX/QFX/CSV).</summary>
    public class BankTransaction
    {
        public DateTime Date { get; init; }
        public decimal Amount { get; init; }          // positive = money in, negative = money out
        public string Description { get; init; } = string.Empty;
        public string FitId { get; init; } = string.Empty;
    }

    /// <summary>A bank transaction with its ledger match (if one was found).</summary>
    public class BankMatchResult
    {
        public BankTransaction Transaction { get; init; } = null!;
        public JournalEntryLine? MatchedLine { get; init; }
        public string MatchDescription { get; init; } = string.Empty;
    }

    /// <summary>
    /// Banking operations: bank reconciliation (cleared/uncleared tracking)
    /// and bank file import (OFX/QFX/CSV) with transaction matching.
    /// </summary>
    public class BankingService
    {
        private readonly AccountingDbContext _context;

        public BankingService(AccountingDbContext context)
        {
            _context = context;
        }

        // ------------------------------------------------------------------
        // Reconciliation
        // ------------------------------------------------------------------

        /// <summary>Uncleared posted ledger lines for an account, dated up to the statement date.</summary>
        public async Task<List<JournalEntryLine>> GetUnclearedLinesAsync(int accountId, DateTime statementDate)
        {
            var cutoff = statementDate.Date.AddDays(1);

            return await _context.JournalEntryLines
                .Include(l => l.JournalEntry)
                .Where(l => l.AccountId == accountId
                         && l.JournalEntry.IsPosted
                         && !l.IsCleared
                         && l.JournalEntry.EntryDate < cutoff)
                .OrderBy(l => l.JournalEntry.EntryDate)
                .ThenBy(l => l.JournalEntryId)
                .ToListAsync();
        }

        /// <summary>Balance already cleared through prior reconciliations (debit-normal).</summary>
        public async Task<decimal> GetClearedBalanceAsync(int accountId)
        {
            var cleared = await _context.JournalEntryLines
                .Where(l => l.AccountId == accountId && l.JournalEntry.IsPosted && l.IsCleared)
                .GroupBy(l => 1)
                .Select(g => new { Debits = g.Sum(x => x.DebitAmount), Credits = g.Sum(x => x.CreditAmount) })
                .FirstOrDefaultAsync();

            return (cleared?.Debits ?? 0) - (cleared?.Credits ?? 0);
        }

        /// <summary>
        /// Completes a reconciliation: marks the selected lines cleared and
        /// records the session. The caller must verify the difference is zero.
        /// </summary>
        public async Task<Reconciliation> CompleteReconciliationAsync(int accountId,
            DateTime statementDate, decimal statementEndingBalance, IReadOnlyList<int> clearedLineIds)
        {
            var reconciliation = new Reconciliation
            {
                AccountId = accountId,
                StatementDate = statementDate.Date,
                StatementEndingBalance = statementEndingBalance
            };
            _context.Reconciliations.Add(reconciliation);
            await _context.SaveChangesAsync();

            foreach (int lineId in clearedLineIds)
            {
                var line = await _context.JournalEntryLines.FirstAsync(l => l.Id == lineId);
                line.IsCleared = true;
                line.ClearedDate = statementDate.Date;
                line.ReconciliationId = reconciliation.Id;
            }

            reconciliation.ClearedBalance = statementEndingBalance;
            await _context.SaveChangesAsync();
            return reconciliation;
        }

        /// <summary>Prior reconciliations for an account, newest first.</summary>
        public async Task<List<Reconciliation>> GetReconciliationHistoryAsync(int accountId)
        {
            return await _context.Reconciliations
                .Where(r => r.AccountId == accountId)
                .OrderByDescending(r => r.StatementDate)
                .ToListAsync();
        }

        // ------------------------------------------------------------------
        // Bank file parsing
        // ------------------------------------------------------------------

        /// <summary>Parses an OFX/QFX or CSV bank file by extension.</summary>
        public static List<BankTransaction> ParseBankFile(string filePath)
        {
            string extension = Path.GetExtension(filePath).ToLowerInvariant();
            string content = File.ReadAllText(filePath);

            return extension is ".ofx" or ".qfx"
                ? ParseOfx(content)
                : ParseCsv(content);
        }

        /// <summary>
        /// Parses OFX/QFX (SGML or XML flavor): each STMTTRN block's
        /// DTPOSTED, TRNAMT, NAME/MEMO, and FITID.
        /// </summary>
        public static List<BankTransaction> ParseOfx(string content)
        {
            var transactions = new List<BankTransaction>();

            var blocks = Regex.Matches(content, @"<STMTTRN>(.*?)</STMTTRN>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            foreach (Match block in blocks)
            {
                string body = block.Groups[1].Value;

                static string Tag(string source, string tag)
                {
                    var match = Regex.Match(source, $@"<{tag}>([^<\r\n]*)", RegexOptions.IgnoreCase);
                    return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
                }

                string dateRaw = Tag(body, "DTPOSTED");
                string amountRaw = Tag(body, "TRNAMT");
                string name = Tag(body, "NAME");
                string memo = Tag(body, "MEMO");
                string fitId = Tag(body, "FITID");

                if (dateRaw.Length < 8 ||
                    !decimal.TryParse(amountRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amount))
                    continue;

                if (!DateTime.TryParseExact(dateRaw[..8], "yyyyMMdd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
                    continue;

                transactions.Add(new BankTransaction
                {
                    Date = date,
                    Amount = amount,
                    Description = string.IsNullOrWhiteSpace(name) ? memo : name,
                    FitId = fitId
                });
            }

            return transactions;
        }

        /// <summary>
        /// Parses a CSV bank export. Detects date/amount/description columns by
        /// header name; supports separate Debit/Credit columns.
        /// </summary>
        public static List<BankTransaction> ParseCsv(string content)
        {
            var transactions = new List<BankTransaction>();
            var lines = content.Split('\n')
                .Select(l => l.TrimEnd('\r'))
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();
            if (lines.Count < 2) return transactions;

            static List<string> SplitCsvLine(string line)
            {
                var fields = new List<string>();
                var current = new System.Text.StringBuilder();
                bool inQuotes = false;
                foreach (char c in line)
                {
                    if (c == '"') inQuotes = !inQuotes;
                    else if (c == ',' && !inQuotes)
                    {
                        fields.Add(current.ToString().Trim());
                        current.Clear();
                    }
                    else current.Append(c);
                }
                fields.Add(current.ToString().Trim());
                return fields;
            }

            var headers = SplitCsvLine(lines[0]).Select(h => h.ToLowerInvariant()).ToList();

            int FindColumn(params string[] names) =>
                headers.FindIndex(h => names.Any(n => h.Contains(n)));

            int dateCol = FindColumn("date");
            int amountCol = FindColumn("amount");
            int descCol = FindColumn("description", "memo", "payee", "name", "details");
            int debitCol = FindColumn("debit", "withdrawal");
            int creditCol = FindColumn("credit", "deposit");

            if (dateCol < 0 || (amountCol < 0 && debitCol < 0 && creditCol < 0))
                throw new InvalidOperationException(
                    "Could not find Date and Amount (or Debit/Credit) columns in the CSV header row.");

            foreach (var line in lines.Skip(1))
            {
                var fields = SplitCsvLine(line);
                if (fields.Count <= dateCol) continue;

                if (!DateTime.TryParse(fields[dateCol], CultureInfo.GetCultureInfo("en-US"),
                        DateTimeStyles.None, out DateTime date))
                    continue;

                static decimal ParseMoney(string raw)
                {
                    raw = raw.Replace("$", "").Replace(",", "").Trim();
                    if (raw.StartsWith("(") && raw.EndsWith(")"))
                        raw = "-" + raw[1..^1];
                    return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal d) ? d : 0;
                }

                decimal amount = 0;
                if (amountCol >= 0 && fields.Count > amountCol && fields[amountCol].Length > 0)
                {
                    amount = ParseMoney(fields[amountCol]);
                }
                else
                {
                    if (debitCol >= 0 && fields.Count > debitCol && fields[debitCol].Length > 0)
                        amount = -Math.Abs(ParseMoney(fields[debitCol]));
                    if (creditCol >= 0 && fields.Count > creditCol && fields[creditCol].Length > 0)
                        amount = Math.Abs(ParseMoney(fields[creditCol]));
                }

                if (amount == 0) continue;

                transactions.Add(new BankTransaction
                {
                    Date = date,
                    Amount = amount,
                    Description = descCol >= 0 && fields.Count > descCol ? fields[descCol] : string.Empty
                });
            }

            return transactions;
        }

        // ------------------------------------------------------------------
        // Transaction matching
        // ------------------------------------------------------------------

        /// <summary>
        /// Matches bank transactions against uncleared ledger lines on the
        /// account: same amount (positive matches a debit, negative a credit)
        /// within ±7 days. Each ledger line matches at most one transaction.
        /// </summary>
        public async Task<List<BankMatchResult>> MatchTransactionsAsync(int accountId,
            IReadOnlyList<BankTransaction> transactions)
        {
            var unclearedLines = await _context.JournalEntryLines
                .Include(l => l.JournalEntry)
                .Where(l => l.AccountId == accountId
                         && l.JournalEntry.IsPosted
                         && !l.IsCleared)
                .ToListAsync();

            var usedLineIds = new HashSet<int>();
            var results = new List<BankMatchResult>();

            foreach (var transaction in transactions.OrderBy(t => t.Date))
            {
                JournalEntryLine? match = unclearedLines
                    .Where(l => !usedLineIds.Contains(l.Id))
                    .Where(l => transaction.Amount > 0
                        ? Math.Abs(l.DebitAmount - transaction.Amount) < 0.005m && l.DebitAmount > 0
                        : Math.Abs(l.CreditAmount + transaction.Amount) < 0.005m && l.CreditAmount > 0)
                    .Where(l => Math.Abs((l.JournalEntry.EntryDate.Date - transaction.Date.Date).Days) <= 7)
                    .OrderBy(l => Math.Abs((l.JournalEntry.EntryDate.Date - transaction.Date.Date).Days))
                    .FirstOrDefault();

                if (match != null)
                    usedLineIds.Add(match.Id);

                results.Add(new BankMatchResult
                {
                    Transaction = transaction,
                    MatchedLine = match,
                    MatchDescription = match != null
                        ? $"{match.JournalEntry.JournalNumber} - {match.JournalEntry.Description}"
                        : "(no match)"
                });
            }

            return results;
        }
    }
}
