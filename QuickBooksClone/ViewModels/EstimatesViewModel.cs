using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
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
    public class EstimatesViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private ObservableCollection<Estimate> _estimates = new();
        private Estimate? _selectedEstimate;

        public EstimatesViewModel(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;

            NewEstimateCommand = new RelayCommand(_ => NewEstimate());
            EditEstimateCommand = new RelayCommand(_ => EditEstimate(),
                _ => SelectedEstimate != null && SelectedEstimate.Status != EstimateStatus.Converted);
            MarkAcceptedCommand = new AsyncRelayCommand(async _ => await SetStatusAsync(EstimateStatus.Accepted),
                _ => SelectedEstimate is { Status: EstimateStatus.Draft or EstimateStatus.Sent });
            MarkRejectedCommand = new AsyncRelayCommand(async _ => await SetStatusAsync(EstimateStatus.Rejected),
                _ => SelectedEstimate is { Status: EstimateStatus.Draft or EstimateStatus.Sent });
            ConvertCommand = new AsyncRelayCommand(async _ => await ConvertToInvoiceAsync(),
                _ => SelectedEstimate != null && SelectedEstimate.Status != EstimateStatus.Converted);
            DeleteCommand = new AsyncRelayCommand(async _ => await DeleteAsync(),
                _ => SelectedEstimate != null && SelectedEstimate.Status != EstimateStatus.Converted);
            RefreshCommand = new AsyncRelayCommand(async _ => await LoadAsync());

            RunSafe(LoadAsync);
        }

        public ObservableCollection<Estimate> Estimates
        {
            get => _estimates;
            set => SetProperty(ref _estimates, value);
        }

        public Estimate? SelectedEstimate
        {
            get => _selectedEstimate;
            set => SetProperty(ref _selectedEstimate, value);
        }

        public ICommand NewEstimateCommand { get; }
        public ICommand EditEstimateCommand { get; }
        public ICommand MarkAcceptedCommand { get; }
        public ICommand MarkRejectedCommand { get; }
        public ICommand ConvertCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadAsync()
        {
            try
            {
                var estimates = await _context.Estimates
                    .Include(e => e.Customer)
                    .Include(e => e.Lines)
                    .OrderByDescending(e => e.EstimateDate)
                    .ThenByDescending(e => e.Id)
                    .ToListAsync();
                Estimates = new ObservableCollection<Estimate>(estimates);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Load Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewEstimate()
        {
            var window = new EstimateEditorWindow(_context) { Owner = Application.Current.MainWindow };
            if (window.ShowDialog() == true)
                RunSafe(LoadAsync);
        }

        private void EditEstimate()
        {
            if (SelectedEstimate == null) return;
            var window = new EstimateEditorWindow(_context, SelectedEstimate) { Owner = Application.Current.MainWindow };
            if (window.ShowDialog() == true)
                RunSafe(LoadAsync);
        }

        private async Task SetStatusAsync(EstimateStatus status)
        {
            if (SelectedEstimate == null) return;
            SelectedEstimate.Status = status;
            SelectedEstimate.ModifiedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            await LoadAsync();
        }

        /// <summary>Creates a draft invoice from the estimate and marks it converted.</summary>
        private async Task ConvertToInvoiceAsync()
        {
            if (SelectedEstimate == null) return;

            var confirm = MessageBox.Show(
                $"Convert estimate {SelectedEstimate.EstimateNumber} ({SelectedEstimate.Total:C}) to a draft invoice?",
                "Convert to Invoice", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                var estimate = SelectedEstimate;
                var customer = await _context.Customers.FirstAsync(c => c.Id == estimate.CustomerId);

                var invoice = new Invoice
                {
                    InvoiceNumber = await _postingService.NextInvoiceNumberAsync(),
                    CustomerId = estimate.CustomerId,
                    InvoiceDate = DateTime.Today,
                    DueDate = PaymentTermsHelper.GetDueDate(DateTime.Today, customer.PaymentTerms),
                    Status = InvoiceStatus.Draft,
                    TaxGroupId = estimate.TaxGroupId,
                    TaxRate = estimate.TaxRate,
                    Notes = $"From estimate {estimate.EstimateNumber}. {estimate.Notes}".Trim()
                };

                int lineNo = 1;
                foreach (var line in estimate.Lines.OrderBy(l => l.LineNumber))
                {
                    invoice.InvoiceLines.Add(new InvoiceLine
                    {
                        LineNumber = lineNo++,
                        ItemId = line.ItemId,
                        Description = line.Description,
                        Quantity = line.Quantity,
                        UnitPrice = line.UnitPrice,
                        AccountId = line.AccountId,
                        IsTaxable = line.IsTaxable
                    });
                }

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                estimate.Status = EstimateStatus.Converted;
                estimate.ConvertedInvoiceId = invoice.Id;
                estimate.ModifiedDate = DateTime.Now;
                await _context.SaveChangesAsync();

                MessageBox.Show(
                    $"Draft invoice {invoice.InvoiceNumber} created from estimate {estimate.EstimateNumber}.\n" +
                    "Review and post it from the Invoices screen.",
                    "Converted", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Convert Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task DeleteAsync()
        {
            if (SelectedEstimate == null) return;

            var confirm = MessageBox.Show(
                $"Delete estimate {SelectedEstimate.EstimateNumber}? Estimates never post, so there is no ledger impact.",
                "Delete Estimate", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _context.Estimates.Remove(SelectedEstimate);
            await _context.SaveChangesAsync();
            await LoadAsync();
        }
    }
}
