using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace QuickBooksClone.Data
{
    public class AccountingDbContext : DbContext
    {
        public AccountingDbContext(DbContextOptions<AccountingDbContext> options)
            : base(options)
        {
        }

        public DbSet<Account> Accounts { get; set; } = null!;
        public DbSet<Customer> Customers { get; set; } = null!;
        public DbSet<Vendor> Vendors { get; set; } = null!;
        public DbSet<Invoice> Invoices { get; set; } = null!;
        public DbSet<InvoiceLine> InvoiceLines { get; set; } = null!;
        public DbSet<Bill> Bills { get; set; } = null!;
        public DbSet<BillLine> BillLines { get; set; } = null!;
        public DbSet<Payment> Payments { get; set; } = null!;
        public DbSet<PaymentApplication> PaymentApplications { get; set; } = null!;
        public DbSet<JournalEntry> JournalEntries { get; set; } = null!;
        public DbSet<JournalEntryLine> JournalEntryLines { get; set; } = null!;
        public DbSet<CompanySettings> CompanySettings { get; set; } = null!;
        public DbSet<TaxRate> TaxRates { get; set; } = null!;
        public DbSet<TaxGroup> TaxGroups { get; set; } = null!;
        public DbSet<TaxGroupComponent> TaxGroupComponents { get; set; } = null!;
        public DbSet<Deposit> Deposits { get; set; } = null!;
        public DbSet<DepositLine> DepositLines { get; set; } = null!;
        public DbSet<Reconciliation> Reconciliations { get; set; } = null!;
        public DbSet<Item> Items { get; set; } = null!;
        public DbSet<Estimate> Estimates { get; set; } = null!;
        public DbSet<EstimateLine> EstimateLines { get; set; } = null!;
        public DbSet<RecurringTemplate> RecurringTemplates { get; set; } = null!;
        public DbSet<TrackingClass> TrackingClasses { get; set; } = null!;
        public DbSet<MemorizedReport> MemorizedReports { get; set; } = null!;
        public DbSet<AuditLog> AuditLogs { get; set; } = null!;
        public DbSet<User> Users { get; set; } = null!;

        // ------------------------------------------------------------------
        // Audit trail: every add/modify/delete is logged with the current user.
        // ------------------------------------------------------------------

        private bool _auditSuppressed;

        public override int SaveChanges()
        {
            var pending = CollectAuditEntries();
            int result = base.SaveChanges();
            WriteAuditEntries(pending);
            if (pending.Count > 0) base.SaveChanges();
            return result;
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var pending = CollectAuditEntries();
            int result = await base.SaveChangesAsync(cancellationToken);
            WriteAuditEntries(pending);
            if (pending.Count > 0) await base.SaveChangesAsync(cancellationToken);
            return result;
        }

        private List<(EntityEntry Entry, string Action, string Details)> CollectAuditEntries()
        {
            var pending = new List<(EntityEntry, string, string)>();
            if (_auditSuppressed) return pending;

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.Entity is AuditLog) continue;
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

                string details = entry.State == EntityState.Modified
                    ? "Changed: " + string.Join(", ", entry.Properties
                        .Where(p => p.IsModified)
                        .Select(p => p.Metadata.Name)
                        .Take(20))
                    : string.Empty;

                pending.Add((entry, entry.State.ToString(), details));
            }

            return pending;
        }

        private void WriteAuditEntries(List<(EntityEntry Entry, string Action, string Details)> pending)
        {
            if (pending.Count == 0) return;

            _auditSuppressed = true;
            try
            {
                foreach (var (entry, action, details) in pending)
                {
                    string key = string.Empty;
                    var keyProperty = entry.Metadata.FindPrimaryKey()?.Properties.FirstOrDefault();
                    if (keyProperty != null)
                        key = entry.Property(keyProperty.Name).CurrentValue?.ToString() ?? string.Empty;

                    AuditLogs.Add(new AuditLog
                    {
                        Timestamp = DateTime.Now,
                        UserName = CurrentUser.Name,
                        Action = action,
                        EntityType = entry.Metadata.ClrType.Name,
                        EntityKey = key,
                        Details = details
                    });
                }
            }
            finally
            {
                _auditSuppressed = false;
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure Account
            modelBuilder.Entity<Account>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.AccountNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.Balance).HasPrecision(18, 2);

                entity.HasOne(e => e.ParentAccount)
                    .WithMany(e => e.SubAccounts)
                    .HasForeignKey(e => e.ParentAccountId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.AccountNumber).IsUnique();
            });

            // Configure Customer
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.CustomerNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.CompanyName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Email).HasMaxLength(100);
                entity.Property(e => e.Phone).HasMaxLength(50);
                entity.Property(e => e.Balance).HasPrecision(18, 2);
                entity.Property(e => e.CreditLimit).HasPrecision(18, 2);

                entity.HasIndex(e => e.CustomerNumber).IsUnique();
            });

            // Configure Vendor
            modelBuilder.Entity<Vendor>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.VendorNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.CompanyName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Email).HasMaxLength(100);
                entity.Property(e => e.Phone).HasMaxLength(50);
                entity.Property(e => e.Balance).HasPrecision(18, 2);

                entity.HasIndex(e => e.VendorNumber).IsUnique();
            });

            // Configure Invoice
            modelBuilder.Entity<Invoice>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.InvoiceNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.TaxRate).HasPrecision(5, 2);
                entity.Property(e => e.AmountPaid).HasPrecision(18, 2);

                entity.HasOne(e => e.Customer)
                    .WithMany(e => e.Invoices)
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.TaxGroup)
                    .WithMany()
                    .HasForeignKey(e => e.TaxGroupId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(e => e.InvoiceNumber).IsUnique();
            });

            // Configure InvoiceLine
            modelBuilder.Entity<InvoiceLine>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.Quantity).HasPrecision(18, 4);
                entity.Property(e => e.UnitPrice).HasPrecision(18, 2);

                entity.HasOne(e => e.Invoice)
                    .WithMany(e => e.InvoiceLines)
                    .HasForeignKey(e => e.InvoiceId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Account)
                    .WithMany()
                    .HasForeignKey(e => e.AccountId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configure Bill
            modelBuilder.Entity<Bill>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.BillNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.TaxRate).HasPrecision(5, 2);
                entity.Property(e => e.AmountPaid).HasPrecision(18, 2);

                entity.HasOne(e => e.Vendor)
                    .WithMany(e => e.Bills)
                    .HasForeignKey(e => e.VendorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.BillNumber).IsUnique();
            });

            // Configure BillLine
            modelBuilder.Entity<BillLine>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.Quantity).HasPrecision(18, 4);
                entity.Property(e => e.UnitPrice).HasPrecision(18, 2);

                entity.HasOne(e => e.Bill)
                    .WithMany(e => e.BillLines)
                    .HasForeignKey(e => e.BillId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Account)
                    .WithMany()
                    .HasForeignKey(e => e.AccountId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configure Payment
            modelBuilder.Entity<Payment>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.PaymentNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Amount).HasPrecision(18, 2);

                entity.HasOne(e => e.Customer)
                    .WithMany()
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Vendor)
                    .WithMany()
                    .HasForeignKey(e => e.VendorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.DepositToAccount)
                    .WithMany()
                    .HasForeignKey(e => e.DepositToAccountId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.PaymentNumber).IsUnique();
            });

            // Configure PaymentApplication
            modelBuilder.Entity<PaymentApplication>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Amount).HasPrecision(18, 2);

                entity.HasOne(e => e.Payment)
                    .WithMany(e => e.Applications)
                    .HasForeignKey(e => e.PaymentId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Invoice)
                    .WithMany(e => e.PaymentApplications)
                    .HasForeignKey(e => e.InvoiceId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Bill)
                    .WithMany(e => e.PaymentApplications)
                    .HasForeignKey(e => e.BillId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure CompanySettings
            modelBuilder.Entity<CompanySettings>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.CompanyName).HasMaxLength(200);
                entity.Property(e => e.EIN).HasMaxLength(20);
            });

            // Configure Item
            modelBuilder.Entity<Item>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.SalesPrice).HasPrecision(18, 2);

                entity.HasOne(e => e.IncomeAccount)
                    .WithMany()
                    .HasForeignKey(e => e.IncomeAccountId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Configure Estimate
            modelBuilder.Entity<Estimate>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.EstimateNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.TaxRate).HasPrecision(5, 2);

                entity.HasOne(e => e.Customer)
                    .WithMany()
                    .HasForeignKey(e => e.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.TaxGroup)
                    .WithMany()
                    .HasForeignKey(e => e.TaxGroupId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(e => e.EstimateNumber).IsUnique();
            });

            // Configure EstimateLine
            modelBuilder.Entity<EstimateLine>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.Quantity).HasPrecision(18, 4);
                entity.Property(e => e.UnitPrice).HasPrecision(18, 2);

                entity.HasOne(e => e.Estimate)
                    .WithMany(e => e.Lines)
                    .HasForeignKey(e => e.EstimateId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure RecurringTemplate
            modelBuilder.Entity<RecurringTemplate>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            });

            // Configure TrackingClass
            modelBuilder.Entity<TrackingClass>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            });

            // Configure MemorizedReport
            modelBuilder.Entity<MemorizedReport>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            });

            // Configure AuditLog
            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.UserName).HasMaxLength(100);
                entity.Property(e => e.Action).HasMaxLength(20);
                entity.Property(e => e.EntityType).HasMaxLength(100);
                entity.Property(e => e.EntityKey).HasMaxLength(50);
                entity.Property(e => e.Details).HasMaxLength(1000);
                entity.HasIndex(e => e.Timestamp);
            });

            // Configure User
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Username).IsRequired().HasMaxLength(100);
                entity.Property(e => e.DisplayName).HasMaxLength(200);
                entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(200);
                entity.HasIndex(e => e.Username).IsUnique();
            });

            // Configure Deposit
            modelBuilder.Entity<Deposit>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.DepositNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Memo).HasMaxLength(500);

                entity.HasOne(e => e.BankAccount)
                    .WithMany()
                    .HasForeignKey(e => e.BankAccountId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => e.DepositNumber).IsUnique();
            });

            // Configure DepositLine
            modelBuilder.Entity<DepositLine>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Amount).HasPrecision(18, 2);

                entity.HasOne(e => e.Deposit)
                    .WithMany(e => e.Lines)
                    .HasForeignKey(e => e.DepositId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Payment)
                    .WithMany()
                    .HasForeignKey(e => e.PaymentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure Reconciliation
            modelBuilder.Entity<Reconciliation>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.StatementEndingBalance).HasPrecision(18, 2);
                entity.Property(e => e.ClearedBalance).HasPrecision(18, 2);

                entity.HasOne(e => e.Account)
                    .WithMany()
                    .HasForeignKey(e => e.AccountId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure TaxRate
            modelBuilder.Entity<TaxRate>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Rate).HasPrecision(7, 4);

                entity.HasOne(e => e.AgencyVendor)
                    .WithMany()
                    .HasForeignKey(e => e.AgencyVendorId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure TaxGroup
            modelBuilder.Entity<TaxGroup>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            });

            // Configure TaxGroupComponent
            modelBuilder.Entity<TaxGroupComponent>(entity =>
            {
                entity.HasKey(e => e.Id);

                entity.HasOne(e => e.TaxGroup)
                    .WithMany(e => e.Components)
                    .HasForeignKey(e => e.TaxGroupId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.TaxRate)
                    .WithMany()
                    .HasForeignKey(e => e.TaxRateId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure JournalEntry
            modelBuilder.Entity<JournalEntry>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.JournalNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Description).HasMaxLength(500);

                entity.HasIndex(e => e.JournalNumber).IsUnique();
            });

            // Configure JournalEntryLine
            modelBuilder.Entity<JournalEntryLine>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.DebitAmount).HasPrecision(18, 2);
                entity.Property(e => e.CreditAmount).HasPrecision(18, 2);

                entity.HasOne(e => e.JournalEntry)
                    .WithMany(e => e.JournalEntryLines)
                    .HasForeignKey(e => e.JournalEntryId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Account)
                    .WithMany(e => e.JournalEntryLines)
                    .HasForeignKey(e => e.AccountId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Seed initial data
            SeedData(modelBuilder);
        }

        private void SeedData(ModelBuilder modelBuilder)
        {
            // Seed default Chart of Accounts
            modelBuilder.Entity<Account>().HasData(
                // Assets
                new Account { Id = 1, AccountNumber = "1000", Name = "Cash", Type = AccountType.Asset, Category = AccountCategory.CurrentAsset, Balance = 0, IsCashEquivalent = true },
                new Account { Id = 2, AccountNumber = "1200", Name = "Accounts Receivable", Type = AccountType.Asset, Category = AccountCategory.CurrentAsset, Balance = 0 },
                new Account { Id = 3, AccountNumber = "1500", Name = "Inventory", Type = AccountType.Asset, Category = AccountCategory.CurrentAsset, Balance = 0 },
                new Account { Id = 4, AccountNumber = "1700", Name = "Equipment", Type = AccountType.Asset, Category = AccountCategory.FixedAsset, Balance = 0 },

                // Liabilities
                new Account { Id = 5, AccountNumber = "2000", Name = "Accounts Payable", Type = AccountType.Liability, Category = AccountCategory.CurrentLiability, Balance = 0 },
                new Account { Id = 6, AccountNumber = "2100", Name = "Sales Tax Payable", Type = AccountType.Liability, Category = AccountCategory.CurrentLiability, Balance = 0 },
                new Account { Id = 7, AccountNumber = "2500", Name = "Long-term Loan", Type = AccountType.Liability, Category = AccountCategory.LongTermLiability, Balance = 0 },

                // Equity
                new Account { Id = 8, AccountNumber = "3000", Name = "Owner's Equity", Type = AccountType.Equity, Category = AccountCategory.Equity, Balance = 0 },
                new Account { Id = 9, AccountNumber = "3900", Name = "Retained Earnings", Type = AccountType.Equity, Category = AccountCategory.Equity, Balance = 0 },

                // Revenue
                new Account { Id = 10, AccountNumber = "4000", Name = "Sales Revenue", Type = AccountType.Revenue, Category = AccountCategory.Income, Balance = 0 },
                new Account { Id = 11, AccountNumber = "4100", Name = "Service Revenue", Type = AccountType.Revenue, Category = AccountCategory.Income, Balance = 0 },

                // Expenses
                new Account { Id = 12, AccountNumber = "5000", Name = "Cost of Goods Sold", Type = AccountType.Expense, Category = AccountCategory.CostOfGoodsSold, Balance = 0 },
                new Account { Id = 13, AccountNumber = "6000", Name = "Rent Expense", Type = AccountType.Expense, Category = AccountCategory.Expense, Balance = 0 },
                new Account { Id = 14, AccountNumber = "6100", Name = "Utilities Expense", Type = AccountType.Expense, Category = AccountCategory.Expense, Balance = 0 },
                new Account { Id = 15, AccountNumber = "6200", Name = "Salary Expense", Type = AccountType.Expense, Category = AccountCategory.Expense, Balance = 0 },
                new Account { Id = 16, AccountNumber = "6300", Name = "Taxes & Licenses", Type = AccountType.Expense, Category = AccountCategory.Expense, Balance = 0 },
                new Account { Id = 17, AccountNumber = "6900", Name = "Miscellaneous Expense", Type = AccountType.Expense, Category = AccountCategory.Expense, Balance = 0 },
                new Account { Id = 18, AccountNumber = "1050", Name = "Undeposited Funds", Type = AccountType.Asset, Category = AccountCategory.CurrentAsset, Balance = 0, IsCashEquivalent = true }
            );
        }
    }
}
