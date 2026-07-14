using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class AccountsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private ObservableCollection<Account> _accounts = new();
        private Account? _selectedAccount;

        public AccountsViewModel(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;
            AddAccountCommand = new RelayCommand(_ => AddAccount());
            DeleteAccountCommand = new AsyncRelayCommand(async _ => await DeleteAccountAsync(), _ => SelectedAccount != null);
            RecalculateCommand = new AsyncRelayCommand(async _ => await RecalculateAsync());
            SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
            RunSafe(LoadAccountsAsync);
        }

        public ObservableCollection<Account> Accounts
        {
            get => _accounts;
            set => SetProperty(ref _accounts, value);
        }

        public Account? SelectedAccount
        {
            get => _selectedAccount;
            set => SetProperty(ref _selectedAccount, value);
        }

        public ICommand AddAccountCommand { get; }
        public ICommand DeleteAccountCommand { get; }
        public ICommand RecalculateCommand { get; }
        public ICommand SaveCommand { get; }

        private async Task LoadAccountsAsync()
        {
            var accounts = await _context.Accounts
                .OrderBy(a => a.AccountNumber)
                .ToListAsync();

            Accounts = new ObservableCollection<Account>(accounts);
        }

        private void AddAccount()
        {
            var newAccount = new Account
            {
                AccountNumber = $"{_accounts.Count + 1000}",
                Name = "New Account",
                Type = AccountType.Asset,
                Category = AccountCategory.CurrentAsset,
                IsActive = true
            };

            _context.Accounts.Add(newAccount);
            _context.SaveChanges();

            Accounts.Add(newAccount);
            SelectedAccount = newAccount;
        }

        private async Task DeleteAccountAsync()
        {
            if (SelectedAccount == null) return;

            // System/seed accounts and accounts with ledger activity cannot be deleted
            if (SelectedAccount.Id <= 17)
            {
                MessageBox.Show("Built-in accounts cannot be deleted.", "Chart of Accounts",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool hasActivity = await _context.JournalEntryLines
                .AnyAsync(l => l.AccountId == SelectedAccount.Id);
            if (hasActivity)
            {
                MessageBox.Show(
                    "This account has ledger activity and cannot be deleted. Mark it inactive instead.",
                    "Chart of Accounts", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Delete account '{SelectedAccount.AccountNumber} - {SelectedAccount.Name}'? This cannot be undone.",
                "Delete Account", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            _context.Accounts.Remove(SelectedAccount);
            await _context.SaveChangesAsync();
            Accounts.Remove(SelectedAccount);
        }

        private async Task SaveAsync()
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task RecalculateAsync()
        {
            try
            {
                await _postingService.RecalculateBalancesAsync();
                await LoadAccountsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Recalculate Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
