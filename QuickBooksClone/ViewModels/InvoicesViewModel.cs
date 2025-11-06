using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class InvoicesViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Invoice> _invoices = new();
        private Invoice? _selectedInvoice;

        public InvoicesViewModel(AccountingDbContext context)
        {
            _context = context;
            AddInvoiceCommand = new RelayCommand(_ => AddInvoice());
            DeleteInvoiceCommand = new RelayCommand(_ => DeleteInvoice(), _ => SelectedInvoice != null);
            _ = LoadInvoicesAsync();
        }

        public ObservableCollection<Invoice> Invoices
        {
            get => _invoices;
            set => SetProperty(ref _invoices, value);
        }

        public Invoice? SelectedInvoice
        {
            get => _selectedInvoice;
            set => SetProperty(ref _selectedInvoice, value);
        }

        public ICommand AddInvoiceCommand { get; }
        public ICommand DeleteInvoiceCommand { get; }

        private async Task LoadInvoicesAsync()
        {
            var invoices = await _context.Invoices
                .Include(i => i.Customer)
                .Include(i => i.InvoiceLines)
                .OrderByDescending(i => i.InvoiceDate)
                .ToListAsync();

            Invoices = new ObservableCollection<Invoice>(invoices);
        }

        private async void AddInvoice()
        {
            var firstCustomer = await _context.Customers.FirstOrDefaultAsync();
            if (firstCustomer == null)
            {
                return; // Need at least one customer
            }

            var newInvoice = new Invoice
            {
                InvoiceNumber = $"INV{_invoices.Count + 1:D4}",
                CustomerId = firstCustomer.Id,
                InvoiceDate = System.DateTime.Now,
                DueDate = System.DateTime.Now.AddDays(30),
                Status = InvoiceStatus.Draft
            };

            _context.Invoices.Add(newInvoice);
            await _context.SaveChangesAsync();

            await LoadInvoicesAsync();
            SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == newInvoice.Id);
        }

        private async void DeleteInvoice()
        {
            if (SelectedInvoice != null)
            {
                _context.Invoices.Remove(SelectedInvoice);
                await _context.SaveChangesAsync();
                Invoices.Remove(SelectedInvoice);
            }
        }
    }
}
