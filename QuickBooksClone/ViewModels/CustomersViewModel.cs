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
        private System.Collections.Generic.List<Customer> _allCustomers = new();
        private Customer? _selectedCustomer;
        private string _filterText = string.Empty;

        public CustomersViewModel(AccountingDbContext context, ReportingService reportingService)
        {
            _context = context;
            _reportingService = reportingService;
            AddCustomerCommand = new RelayCommand(_ => AddCustomer());
            DeleteCustomerCommand = new AsyncRelayCommand(async _ => await DeleteCustomerAsync(), _ => SelectedCustomer != null);
            StatementCommand = new RelayCommand(_ => OpenStatement());
            SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
            RunSafe(LoadCustomersAsync);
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

        public string FilterText
        {
            get => _filterText;
            set { SetProperty(ref _filterText, value); ApplyFilter(); }
        }

        private void ApplyFilter()
        {
            var filtered = string.IsNullOrWhiteSpace(_filterText)
                ? _allCustomers
                : _allCustomers.Where(c =>
                    c.CompanyName.Contains(_filterText, System.StringComparison.OrdinalIgnoreCase) ||
                    c.ContactName.Contains(_filterText, System.StringComparison.OrdinalIgnoreCase) ||
                    c.Email.Contains(_filterText, System.StringComparison.OrdinalIgnoreCase) ||
                    c.CustomerNumber.Contains(_filterText, System.StringComparison.OrdinalIgnoreCase)).ToList();
            Customers = new ObservableCollection<Customer>(filtered);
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
            _allCustomers = await _context.Customers
                .OrderBy(c => c.CompanyName)
                .ToListAsync();

            ApplyFilter();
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

        private async Task DeleteCustomerAsync()
        {
            if (SelectedCustomer == null) return;

            bool hasActivity = await _context.Invoices.AnyAsync(i => i.CustomerId == SelectedCustomer.Id)
                            || await _context.Payments.AnyAsync(p => p.CustomerId == SelectedCustomer.Id)
                            || await _context.Estimates.AnyAsync(e => e.CustomerId == SelectedCustomer.Id);
            if (hasActivity)
            {
                MessageBox.Show(
                    "This customer has invoices, payments, or estimates and cannot be deleted. " +
                    "Mark them inactive instead.",
                    "Customers", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Delete customer '{SelectedCustomer.CompanyName}'? This cannot be undone.",
                "Delete Customer", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            _context.Customers.Remove(SelectedCustomer);
            await _context.SaveChangesAsync();
            Customers.Remove(SelectedCustomer);
        }
    }
}
