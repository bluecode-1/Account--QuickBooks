using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// First-run wizard: company name, EIN, address, fiscal year, an
    /// industry-based chart of accounts add-on, and the admin user account.
    /// </summary>
    public partial class SetupWizardWindow : Window
    {
        private static readonly Dictionary<string, (string Number, string Name, AccountType Type, AccountCategory Category)[]> IndustryAccounts = new()
        {
            ["General Business"] = Array.Empty<(string, string, AccountType, AccountCategory)>(),
            ["Professional Services"] = new[]
            {
                ("4200", "Consulting Income", AccountType.Revenue, AccountCategory.Income),
                ("6400", "Professional Liability Insurance", AccountType.Expense, AccountCategory.Expense),
                ("6410", "Continuing Education", AccountType.Expense, AccountCategory.Expense),
                ("6420", "Software Subscriptions", AccountType.Expense, AccountCategory.Expense)
            },
            ["Retail"] = new[]
            {
                ("1510", "Merchandise Inventory", AccountType.Asset, AccountCategory.CurrentAsset),
                ("4300", "Merchandise Sales", AccountType.Revenue, AccountCategory.Income),
                ("5100", "Freight-In", AccountType.Expense, AccountCategory.CostOfGoodsSold),
                ("6430", "Merchant Card Fees", AccountType.Expense, AccountCategory.Expense),
                ("6440", "Store Supplies", AccountType.Expense, AccountCategory.Expense)
            },
            ["Construction / Trades"] = new[]
            {
                ("1520", "Construction in Progress", AccountType.Asset, AccountCategory.CurrentAsset),
                ("4400", "Contract Income", AccountType.Revenue, AccountCategory.Income),
                ("5200", "Subcontractor Costs", AccountType.Expense, AccountCategory.CostOfGoodsSold),
                ("5210", "Job Materials", AccountType.Expense, AccountCategory.CostOfGoodsSold),
                ("6450", "Equipment Rental", AccountType.Expense, AccountCategory.Expense),
                ("6460", "Permits & Fees", AccountType.Expense, AccountCategory.Expense)
            },
            ["Restaurant / Food Service"] = new[]
            {
                ("1530", "Food Inventory", AccountType.Asset, AccountCategory.CurrentAsset),
                ("4500", "Food Sales", AccountType.Revenue, AccountCategory.Income),
                ("4510", "Beverage Sales", AccountType.Revenue, AccountCategory.Income),
                ("5300", "Food Costs", AccountType.Expense, AccountCategory.CostOfGoodsSold),
                ("5310", "Beverage Costs", AccountType.Expense, AccountCategory.CostOfGoodsSold),
                ("6470", "Kitchen Supplies", AccountType.Expense, AccountCategory.Expense)
            }
        };

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;

        public SetupWizardWindow(AccountingDbContext context, PostingService postingService)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;

            FiscalMonthCombo.ItemsSource = Enumerable.Range(1, 12)
                .Select(m => CultureInfo.GetCultureInfo("en-US").DateTimeFormat.GetMonthName(m))
                .ToList();
            FiscalMonthCombo.SelectedIndex = 0;

            IndustryCombo.ItemsSource = IndustryAccounts.Keys.ToList();
            IndustryCombo.SelectedIndex = 0;
        }

        private async void Finish_Click(object sender, RoutedEventArgs e)
        {
            // Validate
            if (string.IsNullOrWhiteSpace(CompanyNameBox.Text))
            {
                StatusText.Text = "Enter the company name.";
                return;
            }
            if (!string.IsNullOrWhiteSpace(EinBox.Text) && !TaxIdFormatter.IsValid(EinBox.Text))
            {
                StatusText.Text = "The EIN must contain exactly 9 digits (or be left blank).";
                return;
            }
            if (string.IsNullOrWhiteSpace(AdminUserBox.Text))
            {
                StatusText.Text = "Enter the admin username.";
                return;
            }
            if (AdminPasswordBox.Password.Length < 6)
            {
                StatusText.Text = "The admin password must be at least 6 characters.";
                return;
            }
            if (AdminPasswordBox.Password != ConfirmPasswordBox.Password)
            {
                StatusText.Text = "The passwords do not match.";
                return;
            }

            try
            {
                // Company settings
                var settings = await _postingService.GetSettingsAsync();
                settings.CompanyName = CompanyNameBox.Text.Trim();
                settings.EIN = TaxIdFormatter.FormatEin(EinBox.Text);
                settings.Address = AddressBox.Text;
                settings.FiscalYearStartMonth = FiscalMonthCombo.SelectedIndex + 1;
                settings.SetupCompleted = true;

                // Industry chart-of-accounts additions
                string industry = IndustryCombo.SelectedItem?.ToString() ?? "General Business";
                foreach (var (number, name, type, category) in IndustryAccounts[industry])
                {
                    bool exists = await _context.Accounts.AnyAsync(a => a.AccountNumber == number);
                    if (!exists)
                    {
                        _context.Accounts.Add(new Account
                        {
                            AccountNumber = number,
                            Name = name,
                            Type = type,
                            Category = category,
                            IsActive = true
                        });
                    }
                }

                // Admin user
                _context.Users.Add(new User
                {
                    Username = AdminUserBox.Text.Trim(),
                    DisplayName = AdminUserBox.Text.Trim(),
                    PasswordHash = PasswordHasher.Hash(AdminPasswordBox.Password),
                    Role = UserRole.Admin
                });

                await _context.SaveChangesAsync();

                CurrentUser.Name = AdminUserBox.Text.Trim();
                CurrentUser.Role = UserRole.Admin;

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
        }
    }
}
