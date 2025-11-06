using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class AccountsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Account> _accounts = new();
        private Account? _selectedAccount;

        public AccountsViewModel(AccountingDbContext context)
        {
            _context = context;
            AddAccountCommand = new RelayCommand(_ => AddAccount());
            DeleteAccountCommand = new RelayCommand(_ => DeleteAccount(), _ => SelectedAccount != null);
            _ = LoadAccountsAsync();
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

        private void DeleteAccount()
        {
            if (SelectedAccount != null && SelectedAccount.Id > 15) // Don't delete seed accounts
            {
                _context.Accounts.Remove(SelectedAccount);
                _context.SaveChanges();
                Accounts.Remove(SelectedAccount);
            }
        }
    }
}
