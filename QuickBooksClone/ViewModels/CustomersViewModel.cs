using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Views;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class CustomersViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly ReportingService _reportingService;
        private ObservableCollection<Customer> _customers = new();
        private Customer? _selectedCustomer;

        public CustomersViewModel(AccountingDbContext context, ReportingService reportingService)
        {
            _context = context;
            _reportingService = reportingService;
            AddCustomerCommand = new RelayCommand(_ => AddCustomer());
            DeleteCustomerCommand = new RelayCommand(_ => DeleteCustomer(), _ => SelectedCustomer != null);
            StatementCommand = new RelayCommand(_ => OpenStatement());
            SaveCommand = new RelayCommand(async _ => await SaveAsync());
            _ = LoadCustomersAsync();
        }

        public ObservableCollection<Customer> Customers
        {
            get => _customers;
            set => SetProperty(ref _customers, value);
        }

        public Customer? SelectedCustomer
        {
            get => _selectedCustomer;
            set => SetProperty(ref _selectedCustomer, value);
        }

        public ICommand AddCustomerCommand { get; }
        public ICommand DeleteCustomerCommand { get; }
        public ICommand StatementCommand { get; }
        public ICommand SaveCommand { get; }

        private void OpenStatement()
        {
            var window = new CustomerStatementWindow(_context, _reportingService, SelectedCustomer?.Id)
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private async Task SaveAsync()
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (System.Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadCustomersAsync()
        {
            var customers = await _context.Customers
                .OrderBy(c => c.CompanyName)
                .ToListAsync();

            Customers = new ObservableCollection<Customer>(customers);
        }

        private void AddCustomer()
        {
            var newCustomer = new Customer
            {
                CustomerNumber = $"CUST{_customers.Count + 1:D4}",
                CompanyName = "New Customer",
                IsActive = true
            };

            _context.Customers.Add(newCustomer);
            _context.SaveChanges();

            Customers.Add(newCustomer);
            SelectedCustomer = newCustomer;
        }

        private void DeleteCustomer()
        {
            if (SelectedCustomer != null)
            {
                _context.Customers.Remove(SelectedCustomer);
                _context.SaveChanges();
                Customers.Remove(SelectedCustomer);
            }
        }
    }
}
