using Microsoft.Extensions.DependencyInjection;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Views;
using System;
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
            NavigateToInvoicesCommand = new RelayCommand(_ => NavigateTo<InvoicesViewModel>());
            NavigateToBillsCommand = new RelayCommand(_ => NavigateTo<BillsViewModel>());
            NavigateToBankingCommand = new RelayCommand(_ => NavigateTo<BankingViewModel>());
            NavigateToAccountsCommand = new RelayCommand(_ => NavigateTo<AccountsViewModel>());
            NavigateToJournalEntriesCommand = new RelayCommand(_ => NavigateTo<JournalEntriesViewModel>());
            NavigateToTaxRatesCommand = new RelayCommand(_ => NavigateTo<TaxRatesViewModel>());
            NavigateToReportsCommand = new RelayCommand(_ => NavigateTo<ReportsViewModel>());
            OpenCompanySettingsCommand = new RelayCommand(_ => OpenCompanySettings());
        }

        public ViewModelBase CurrentViewModel
        {
            get => _currentViewModel;
            set => SetProperty(ref _currentViewModel, value);
        }

        public ICommand NavigateToDashboardCommand { get; }
        public ICommand NavigateToCustomersCommand { get; }
        public ICommand NavigateToVendorsCommand { get; }
        public ICommand NavigateToInvoicesCommand { get; }
        public ICommand NavigateToBillsCommand { get; }
        public ICommand NavigateToBankingCommand { get; }
        public ICommand NavigateToAccountsCommand { get; }
        public ICommand NavigateToJournalEntriesCommand { get; }
        public ICommand NavigateToTaxRatesCommand { get; }
        public ICommand NavigateToReportsCommand { get; }
        public ICommand OpenCompanySettingsCommand { get; }

        private void NavigateTo<TViewModel>() where TViewModel : ViewModelBase
        {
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
    }
}
