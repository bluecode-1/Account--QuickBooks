using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Editor for creating and editing draft invoices. Posted invoices are
    /// immutable - they must be voided instead.
    /// </summary>
    public partial class InvoiceEditorWindow : Window
    {
        public class LineRow : INotifyPropertyChanged
        {
            private string _description = string.Empty;
            private decimal _quantity = 1;
            private decimal _unitPrice;
            private int? _accountId;
            private bool _isTaxable = true;

            public string Description
            {
                get => _description;
                set { _description = value; Notify(nameof(Description)); }
            }

            public decimal Quantity
            {
                get => _quantity;
                set { _quantity = value; Notify(nameof(Quantity)); Notify(nameof(Total)); }
            }

            public decimal UnitPrice
            {
                get => _unitPrice;
                set { _unitPrice = value; Notify(nameof(UnitPrice)); Notify(nameof(Total)); }
            }

            public int? AccountId
            {
                get => _accountId;
                set { _accountId = value; Notify(nameof(AccountId)); }
            }

            public bool IsTaxable
            {
                get => _isTaxable;
                set { _isTaxable = value; Notify(nameof(IsTaxable)); }
            }

            public decimal Total => Quantity * UnitPrice;

            public event PropertyChangedEventHandler? PropertyChanged;
            private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly Invoice? _existing;
        private readonly ObservableCollection<LineRow> _lines = new();
        private readonly TaxGroup _noTax = new() { Id = 0, Name = "No Tax" };

        public InvoiceEditorWindow(AccountingDbContext context, PostingService postingService, Invoice? existing = null)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;
            _existing = existing;

            LinesGrid.ItemsSource = _lines;
            _lines.CollectionChanged += (_, _) => UpdateTotals();

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            var customers = await _context.Customers
                .Where(c => c.IsActive)
                .OrderBy(c => c.CompanyName)
                .ToListAsync();
            CustomerCombo.ItemsSource = customers;

            var incomeAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Revenue && a.IsActive)
                .OrderBy(a => a.AccountNumber)
                .ToListAsync();
            LineAccountColumn.ItemsSource = incomeAccounts;

            var taxGroups = await _context.TaxGroups
                .Include(g => g.Components).ThenInclude(c => c.TaxRate)
                .Where(g => g.IsActive)
                .OrderBy(g => g.Name)
                .ToListAsync();
            taxGroups.Insert(0, _noTax);
            TaxGroupCombo.ItemsSource = taxGroups;
            TaxGroupCombo.SelectedItem = _noTax;

            if (_existing != null)
            {
                TitleText.Text = $"Edit Invoice {_existing.InvoiceNumber}";
                CustomerCombo.SelectedValue = _existing.CustomerId;
                InvoiceNumberBox.Text = _existing.InvoiceNumber;
                InvoiceDatePicker.SelectedDate = _existing.InvoiceDate;
                DueDatePicker.SelectedDate = _existing.DueDate;
                NotesBox.Text = _existing.Notes;

                if (_existing.TaxGroupId.HasValue)
                {
                    var match = taxGroups.FirstOrDefault(g => g.Id == _existing.TaxGroupId.Value);
                    if (match != null) TaxGroupCombo.SelectedItem = match;
                }

                foreach (var line in _existing.InvoiceLines.OrderBy(l => l.LineNumber))
                {
                    var row = new LineRow
                    {
                        Description = line.Description,
                        Quantity = line.Quantity,
                        UnitPrice = line.UnitPrice,
                        AccountId = line.AccountId,
                        IsTaxable = line.IsTaxable
                    };
                    row.PropertyChanged += (_, _) => UpdateTotals();
                    _lines.Add(row);
                }
            }
            else
            {
                InvoiceNumberBox.Text = await _postingService.NextInvoiceNumberAsync();
                InvoiceDatePicker.SelectedDate = DateTime.Today;
                DueDatePicker.SelectedDate = DateTime.Today.AddDays(30);
                AddNewLine();
            }

            UpdateTotals();
        }

        private void AddNewLine()
        {
            var row = new LineRow();
            row.PropertyChanged += (_, _) => UpdateTotals();
            _lines.Add(row);
        }

        private void AddLine_Click(object sender, RoutedEventArgs e) => AddNewLine();

        private void RemoveLine_Click(object sender, RoutedEventArgs e)
        {
            if (LinesGrid.SelectedItem is LineRow row)
                _lines.Remove(row);
        }

        private void LinesGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
        {
            // Commit happens after this event; defer the totals refresh
            Dispatcher.BeginInvoke(new Action(UpdateTotals), System.Windows.Threading.DispatcherPriority.Background);
        }

        private decimal SelectedTaxRate()
        {
            return TaxGroupCombo.SelectedItem is TaxGroup group ? group.TotalRate : 0;
        }

        private void TaxGroupCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateTotals();
        }

        private void UpdateTotals()
        {
            decimal subtotal = _lines.Sum(l => l.Total);
            decimal taxableSubtotal = _lines.Where(l => l.IsTaxable).Sum(l => l.Total);
            decimal tax = taxableSubtotal * SelectedTaxRate() / 100;
            SubtotalText.Text = subtotal.ToString("C");
            TaxText.Text = tax.ToString("C");
            TotalText.Text = (subtotal + tax).ToString("C");
        }

        private bool Validate(out int customerId)
        {
            customerId = 0;
            LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (CustomerCombo.SelectedValue is not int selectedCustomerId)
            {
                MessageBox.Show("Select a customer.", "Invoice", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (string.IsNullOrWhiteSpace(InvoiceNumberBox.Text))
            {
                MessageBox.Show("Enter an invoice number.", "Invoice", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (InvoiceDatePicker.SelectedDate == null || DueDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the invoice and due dates.", "Invoice", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (!_lines.Any(l => l.Total != 0))
            {
                MessageBox.Show("Add at least one line item with an amount.", "Invoice", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            customerId = selectedCustomerId;
            return true;
        }

        private Invoice BuildInvoice(int customerId)
        {
            var invoice = _existing ?? new Invoice();
            invoice.CustomerId = customerId;
            invoice.InvoiceNumber = InvoiceNumberBox.Text.Trim();
            invoice.InvoiceDate = InvoiceDatePicker.SelectedDate!.Value;
            invoice.DueDate = DueDatePicker.SelectedDate!.Value;

            // Tax group with a rate snapshot, so old invoices keep their tax
            // even if jurisdiction rates change later
            var selectedGroup = TaxGroupCombo.SelectedItem as TaxGroup;
            invoice.TaxGroupId = selectedGroup != null && selectedGroup.Id != 0 ? selectedGroup.Id : null;
            invoice.TaxRate = SelectedTaxRate();

            invoice.Notes = NotesBox.Text;
            invoice.ModifiedDate = DateTime.Now;

            invoice.InvoiceLines.Clear();
            int lineNo = 1;
            foreach (var row in _lines.Where(l => l.Total != 0 || !string.IsNullOrWhiteSpace(l.Description)))
            {
                invoice.InvoiceLines.Add(new InvoiceLine
                {
                    LineNumber = lineNo++,
                    Description = row.Description,
                    Quantity = row.Quantity,
                    UnitPrice = row.UnitPrice,
                    AccountId = row.AccountId,
                    IsTaxable = row.IsTaxable
                });
            }

            return invoice;
        }

        private async void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            if (!Validate(out int customerId)) return;

            try
            {
                var invoice = BuildInvoice(customerId);
                if (invoice.Id == 0)
                    _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void SaveAndPost_Click(object sender, RoutedEventArgs e)
        {
            if (!Validate(out int customerId)) return;

            try
            {
                var invoice = BuildInvoice(customerId);
                if (invoice.Id == 0)
                    _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                await _postingService.PostInvoiceAsync(invoice);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Post Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
