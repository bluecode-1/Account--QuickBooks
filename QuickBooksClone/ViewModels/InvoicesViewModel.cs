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
        private Invoice? _selectedInvoice;

        public InvoicesViewModel(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;

            NewInvoiceCommand = new RelayCommand(_ => NewInvoice());
            EditInvoiceCommand = new RelayCommand(_ => EditInvoice(),
                _ => SelectedInvoice?.Status == InvoiceStatus.Draft);
            PostInvoiceCommand = new RelayCommand(async _ => await PostInvoiceAsync(),
                _ => SelectedInvoice?.Status == InvoiceStatus.Draft);
            ReceivePaymentCommand = new RelayCommand(_ => ReceivePayment());
            VoidInvoiceCommand = new RelayCommand(async _ => await VoidInvoiceAsync(),
                _ => SelectedInvoice != null
                     && SelectedInvoice.Status != InvoiceStatus.Draft
                     && SelectedInvoice.Status != InvoiceStatus.Void);
            DeleteDraftCommand = new RelayCommand(async _ => await DeleteDraftAsync(),
                _ => SelectedInvoice?.Status == InvoiceStatus.Draft);
            RefreshCommand = new RelayCommand(async _ => await LoadInvoicesAsync());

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

        public ICommand NewInvoiceCommand { get; }
        public ICommand EditInvoiceCommand { get; }
        public ICommand PostInvoiceCommand { get; }
        public ICommand ReceivePaymentCommand { get; }
        public ICommand VoidInvoiceCommand { get; }
        public ICommand DeleteDraftCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadInvoicesAsync()
        {
            try
            {
                var invoices = await _context.Invoices
                    .Include(i => i.Customer)
                    .Include(i => i.InvoiceLines)
                    .OrderByDescending(i => i.InvoiceDate)
                    .ThenByDescending(i => i.Id)
                    .ToListAsync();

                Invoices = new ObservableCollection<Invoice>(invoices);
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
                _ = LoadInvoicesAsync();
        }

        private void EditInvoice()
        {
            if (SelectedInvoice == null) return;

            var window = new InvoiceEditorWindow(_context, _postingService, SelectedInvoice)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                _ = LoadInvoicesAsync();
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
                _ = LoadInvoicesAsync();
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
