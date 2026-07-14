using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class BankingViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly BankingService _bankingService;

        private ObservableCollection<Payment> _undepositedPayments = new();
        private ObservableCollection<Deposit> _recentDeposits = new();
        private Deposit? _selectedDeposit;
        private decimal _undepositedTotal;

        public BankingViewModel(AccountingDbContext context, PostingService postingService, BankingService bankingService)
        {
            _context = context;
            _postingService = postingService;
            _bankingService = bankingService;

            MakeDepositCommand = new RelayCommand(_ => MakeDeposit());
            TransferCommand = new RelayCommand(_ => Transfer());
            ReconcileCommand = new RelayCommand(_ => Reconcile());
            ImportCommand = new RelayCommand(_ => Import());
            PrintChecksCommand = new RelayCommand(_ => PrintChecks());
            VoidDepositCommand = new AsyncRelayCommand(async _ => await VoidDepositAsync(),
                _ => SelectedDeposit is { IsVoided: false });
            RefreshCommand = new AsyncRelayCommand(async _ => await LoadAsync());

            RunSafe(LoadAsync);
        }

        public ObservableCollection<Payment> UndepositedPayments
        {
            get => _undepositedPayments;
            set => SetProperty(ref _undepositedPayments, value);
        }

        public ObservableCollection<Deposit> RecentDeposits
        {
            get => _recentDeposits;
            set => SetProperty(ref _recentDeposits, value);
        }

        public Deposit? SelectedDeposit
        {
            get => _selectedDeposit;
            set => SetProperty(ref _selectedDeposit, value);
        }

        public decimal UndepositedTotal
        {
            get => _undepositedTotal;
            set => SetProperty(ref _undepositedTotal, value);
        }

        public ICommand MakeDepositCommand { get; }
        public ICommand TransferCommand { get; }
        public ICommand ReconcileCommand { get; }
        public ICommand ImportCommand { get; }
        public ICommand PrintChecksCommand { get; }
        public ICommand VoidDepositCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadAsync()
        {
            try
            {
                var undeposited = await GetUndepositedPaymentsAsync(_context);
                UndepositedPayments = new ObservableCollection<Payment>(undeposited);
                UndepositedTotal = undeposited.Sum(p => p.Amount);

                var deposits = await _context.Deposits
                    .Include(d => d.BankAccount)
                    .Include(d => d.Lines)
                    .OrderByDescending(d => d.DepositDate)
                    .ThenByDescending(d => d.Id)
                    .Take(25)
                    .ToListAsync();
                RecentDeposits = new ObservableCollection<Deposit>(deposits);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Banking", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Customer payments sitting in Undeposited Funds, not yet in a live deposit.</summary>
        public static async Task<System.Collections.Generic.List<Payment>> GetUndepositedPaymentsAsync(AccountingDbContext context)
        {
            return await context.Payments
                .Include(p => p.Customer)
                .Include(p => p.DepositToAccount)
                .Where(p => p.Type == PaymentType.CustomerPayment
                         && !p.IsVoided
                         && p.DepositToAccount != null
                         && p.DepositToAccount.AccountNumber == PostingService.UndepositedFundsNumber
                         && !context.DepositLines.Any(l => l.PaymentId == p.Id && !l.Deposit.IsVoided))
                .OrderBy(p => p.PaymentDate)
                .ToListAsync();
        }

        private void MakeDeposit()
        {
            var window = new MakeDepositWindow(_context, _postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadAsync);
        }

        private void Transfer()
        {
            var window = new TransferWindow(_context, _postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadAsync);
        }

        private void Reconcile()
        {
            var window = new ReconciliationWindow(_context, _bankingService)
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
            RunSafe(LoadAsync);
        }

        private void Import()
        {
            var window = new BankImportWindow(_context, _postingService, _bankingService)
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
            RunSafe(LoadAsync);
        }

        private void PrintChecks()
        {
            var window = new PrintChecksWindow(_context)
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
            RunSafe(LoadAsync);
        }

        private async Task VoidDepositAsync()
        {
            if (SelectedDeposit == null) return;

            var confirm = MessageBox.Show(
                $"Void deposit {SelectedDeposit.DepositNumber}?\n\n" +
                "A reversing entry will be posted and its payments return to Undeposited Funds.",
                "Void Deposit", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                await _postingService.VoidDepositAsync(SelectedDeposit, "Voided by user");
                await LoadAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Void Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
