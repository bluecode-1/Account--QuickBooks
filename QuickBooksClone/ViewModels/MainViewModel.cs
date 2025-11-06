using Microsoft.Extensions.DependencyInjection;
using System;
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
            NavigateToAccountsCommand = new RelayCommand(_ => NavigateTo<AccountsViewModel>());
            NavigateToJournalEntriesCommand = new RelayCommand(_ => NavigateTo<JournalEntriesViewModel>());
            NavigateToReportsCommand = new RelayCommand(_ => NavigateTo<ReportsViewModel>());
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
        public ICommand NavigateToAccountsCommand { get; }
        public ICommand NavigateToJournalEntriesCommand { get; }
        public ICommand NavigateToReportsCommand { get; }

        private void NavigateTo<TViewModel>() where TViewModel : ViewModelBase
        {
            CurrentViewModel = _serviceProvider.GetRequiredService<TViewModel>();
        }
    }
}
