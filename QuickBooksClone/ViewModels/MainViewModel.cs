using Microsoft.Extensions.DependencyInjection;
using QuickBooksClone.Core.Utils;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Views;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly IServiceProvider _serviceProvider;
        private ViewModelBase _currentViewModel;

        public MainViewModel(
            IServiceProvider serviceProvider,
            DashboardViewModel dashboardViewModel)
        {
            _serviceProvider = serviceProvider;
            _currentViewModel = dashboardViewModel;

            // Navigation commands
            NavigateToDashboardCommand = new RelayCommand(_ => NavigateTo<DashboardViewModel>());
            NavigateToCustomersCommand = new RelayCommand(_ => NavigateTo<CustomersViewModel>());
            NavigateToVendorsCommand = new RelayCommand(_ => NavigateTo<VendorsViewModel>());
            NavigateToItemsCommand = new RelayCommand(_ => NavigateTo<ItemsViewModel>());
            NavigateToEstimatesCommand = new RelayCommand(_ => NavigateTo<EstimatesViewModel>());
            NavigateToInvoicesCommand = new RelayCommand(_ => NavigateTo<InvoicesViewModel>());
            NavigateToBillsCommand = new RelayCommand(_ => NavigateTo<BillsViewModel>());
            NavigateToRecurringCommand = new RelayCommand(_ => NavigateTo<RecurringViewModel>());
            NavigateToBankingCommand = new RelayCommand(_ => NavigateTo<BankingViewModel>());
            NavigateToAccountsCommand = new RelayCommand(_ => NavigateTo<AccountsViewModel>());
            NavigateToJournalEntriesCommand = new RelayCommand(_ => NavigateTo<JournalEntriesViewModel>());
            NavigateToTaxRatesCommand = new RelayCommand(_ => NavigateTo<TaxRatesViewModel>());
            NavigateToReportsCommand = new RelayCommand(_ => NavigateTo<ReportsViewModel>());
            OpenCompanySettingsCommand = new RelayCommand(_ => OpenCompanySettings(), _ => CurrentUser.CanAccessAccounting);
            OpenClassesCommand = new RelayCommand(_ => OpenClasses(), _ => CurrentUser.CanAccessAccounting);
            OpenUsersCommand = new RelayCommand(_ => OpenUsers(), _ => CurrentUser.CanManageUsers);
            OpenBackupCommand = new RelayCommand(_ => OpenBackup(), _ => CurrentUser.CanAccessAccounting);
            OpenAuditLogCommand = new RelayCommand(_ => OpenAuditLog(), _ => CurrentUser.CanAccessAccounting);
        }

        /// <summary>Screens the Sales role may open; everything else needs Accountant or Admin.</summary>
        private static readonly HashSet<Type> SalesAllowed = new()
        {
            typeof(DashboardViewModel),
            typeof(CustomersViewModel),
            typeof(ItemsViewModel),
            typeof(EstimatesViewModel),
            typeof(InvoicesViewModel)
        };

        public string SignedInText =>
            $"Signed in: {CurrentUser.Name} ({CurrentUser.Role})";

        public ViewModelBase CurrentViewModel
        {
            get => _currentViewModel;
            set => SetProperty(ref _currentViewModel, value);
        }

        public ICommand NavigateToDashboardCommand { get; }
        public ICommand NavigateToCustomersCommand { get; }
        public ICommand NavigateToVendorsCommand { get; }
        public ICommand NavigateToItemsCommand { get; }
        public ICommand NavigateToEstimatesCommand { get; }
        public ICommand NavigateToInvoicesCommand { get; }
        public ICommand NavigateToBillsCommand { get; }
        public ICommand NavigateToRecurringCommand { get; }
        public ICommand NavigateToBankingCommand { get; }
        public ICommand NavigateToAccountsCommand { get; }
        public ICommand NavigateToJournalEntriesCommand { get; }
        public ICommand NavigateToTaxRatesCommand { get; }
        public ICommand NavigateToReportsCommand { get; }
        public ICommand OpenCompanySettingsCommand { get; }
        public ICommand OpenClassesCommand { get; }
        public ICommand OpenUsersCommand { get; }
        public ICommand OpenBackupCommand { get; }
        public ICommand OpenAuditLogCommand { get; }

        private void NavigateTo<TViewModel>() where TViewModel : ViewModelBase
        {
            if (!CurrentUser.CanAccessAccounting && !SalesAllowed.Contains(typeof(TViewModel)))
            {
                MessageBox.Show(
                    "Your role (Sales) does not have access to this area. " +
                    "Ask an administrator if you need it.",
                    "Access Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            CurrentViewModel = _serviceProvider.GetRequiredService<TViewModel>();
        }

        private void OpenCompanySettings()
        {
            var window = new CompanySettingsWindow(
                _serviceProvider.GetRequiredService<AccountingDbContext>(),
                _serviceProvider.GetRequiredService<PostingService>())
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private void OpenClasses()
        {
            var window = new ClassesWindow(_serviceProvider.GetRequiredService<AccountingDbContext>())
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private void OpenUsers()
        {
            var window = new UsersWindow(
                _serviceProvider.GetRequiredService<AccountingDbContext>(),
                App.CurrentLicense)
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private void OpenBackup()
        {
            var window = new BackupWindow(_serviceProvider.GetRequiredService<AccountingDbContext>())
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private void OpenAuditLog()
        {
            var window = new AuditLogWindow(_serviceProvider.GetRequiredService<AccountingDbContext>())
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }
    }
}
