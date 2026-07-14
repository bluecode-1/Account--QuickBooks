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
    public class InvoicesViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private ObservableCollection<Invoice> _invoices = new();
        private System.Collections.Generic.List<Invoice> _allInvoices = new();
        private Invoice? _selectedInvoice;
        private string _filterText = string.Empty;

        public InvoicesViewModel(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;

            NewInvoiceCommand = new RelayCommand(_ => NewInvoice());
            EditInvoiceCommand = new RelayCommand(_ => EditInvoice(),
                _ => SelectedInvoice?.Status == InvoiceStatus.Draft);
            PostInvoiceCommand = new AsyncRelayCommand(async _ => await PostInvoiceAsync(),
                _ => SelectedInvoice?.Status == InvoiceStatus.Draft);
            ReceivePaymentCommand = new RelayCommand(_ => ReceivePayment());
            VoidInvoiceCommand = new AsyncRelayCommand(async _ => await VoidInvoiceAsync(),
                _ => SelectedInvoice != null
                     && SelectedInvoice.Status != InvoiceStatus.Draft
                     && SelectedInvoice.Status != InvoiceStatus.Void);
            DeleteDraftCommand = new AsyncRelayCommand(async _ => await DeleteDraftAsync(),
                _ => SelectedInvoice?.Status == InvoiceStatus.Draft);
            PrintInvoiceCommand = new AsyncRelayCommand(async _ => await PrintInvoiceAsync(), _ => SelectedInvoice != null);
            EmailInvoiceCommand = new AsyncRelayCommand(async _ => await EmailInvoiceAsync(), _ => SelectedInvoice != null);
            MakeRecurringCommand = new RelayCommand(_ => MakeRecurring(), _ => SelectedInvoice != null);
            RefreshCommand = new AsyncRelayCommand(async _ => await LoadInvoicesAsync());

            RunSafe(LoadInvoicesAsync);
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

        public string FilterText
        {
            get => _filterText;
            set { SetProperty(ref _filterText, value); ApplyFilter(); }
        }

        /// <summary>Matches invoice number, customer name, status, exact amount, or date.</summary>
        private void ApplyFilter()
        {
            var filtered = _allInvoices.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(_filterText))
            {
                string text = _filterText.Trim();
                bool isAmount = decimal.TryParse(text, out decimal amount);
                bool isDate = DateTime.TryParse(text, out DateTime date);

                filtered = _allInvoices.Where(i =>
                    i.InvoiceNumber.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    i.Customer.CompanyName.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    i.Status.ToString().Contains(text, StringComparison.OrdinalIgnoreCase) ||
                    (isAmount && Math.Abs(i.Total - amount) < 0.005m) ||
                    (isDate && i.InvoiceDate.Date == date.Date));
            }
            Invoices = new ObservableCollection<Invoice>(filtered);
        }

        public ICommand NewInvoiceCommand { get; }
        public ICommand EditInvoiceCommand { get; }
        public ICommand PostInvoiceCommand { get; }
        public ICommand ReceivePaymentCommand { get; }
        public ICommand VoidInvoiceCommand { get; }
        public ICommand DeleteDraftCommand { get; }
        public ICommand PrintInvoiceCommand { get; }
        public ICommand EmailInvoiceCommand { get; }
        public ICommand MakeRecurringCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadInvoicesAsync()
        {
            try
            {
                _allInvoices = await _context.Invoices
                    .Include(i => i.Customer)
                    .Include(i => i.InvoiceLines)
                    .OrderByDescending(i => i.InvoiceDate)
                    .ThenByDescending(i => i.Id)
                    .ToListAsync();

                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Load Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewInvoice()
        {
            var window = new InvoiceEditorWindow(_context, _postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadInvoicesAsync);
        }

        private void EditInvoice()
        {
            if (SelectedInvoice == null) return;

            var window = new InvoiceEditorWindow(_context, _postingService, SelectedInvoice)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadInvoicesAsync);
        }

        private async Task PostInvoiceAsync()
        {
            if (SelectedInvoice == null) return;

            var confirm = MessageBox.Show(
                $"Post invoice {SelectedInvoice.InvoiceNumber} for {SelectedInvoice.Total:C} to the general ledger?",
                "Post Invoice", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                await _postingService.PostInvoiceAsync(SelectedInvoice);
                await LoadInvoicesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Post Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ReceivePayment()
        {
            var window = new ReceivePaymentWindow(_context, _postingService, SelectedInvoice?.CustomerId)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadInvoicesAsync);
        }

        private async Task VoidInvoiceAsync()
        {
            if (SelectedInvoice == null) return;

            var confirm = MessageBox.Show(
                $"Void invoice {SelectedInvoice.InvoiceNumber}?\n\n" +
                "A reversing journal entry will be posted. The invoice itself is kept for the audit trail.",
                "Void Invoice", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                await _postingService.VoidInvoiceAsync(SelectedInvoice, "Voided by user");
                await LoadInvoicesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Void Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task PrintInvoiceAsync()
        {
            if (SelectedInvoice == null) return;

            try
            {
                var settings = await _postingService.GetSettingsAsync();
                Services.InvoicePrinter.Print(SelectedInvoice, settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Print Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task EmailInvoiceAsync()
        {
            if (SelectedInvoice == null) return;

            try
            {
                var settings = await _postingService.GetSettingsAsync();
                Services.InvoicePrinter.Email(SelectedInvoice, settings);

                MessageBox.Show(
                    "Your mail client opened with the invoice email.\n\n" +
                    "Tip: use Print / PDF first (choose 'Microsoft Print to PDF') and attach the PDF before sending.",
                    "Email Invoice", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Email Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MakeRecurring()
        {
            if (SelectedInvoice == null) return;

            var window = new MakeRecurringWindow(
                _context,
                Core.Models.RecurringDocType.Invoice,
                SelectedInvoice.Id,
                $"Monthly - {SelectedInvoice.Customer.CompanyName} ({SelectedInvoice.InvoiceNumber})")
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private async Task DeleteDraftAsync()
        {
            if (SelectedInvoice == null || SelectedInvoice.Status != InvoiceStatus.Draft) return;

            var confirm = MessageBox.Show(
                $"Delete draft invoice {SelectedInvoice.InvoiceNumber}? Drafts are not posted, so no ledger impact.",
                "Delete Draft", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                _context.Invoices.Remove(SelectedInvoice);
                await _context.SaveChangesAsync();
                await LoadInvoicesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Delete Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
