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
    /// Editor for creating and editing draft bills. Posted bills are
    /// immutable - they must be voided instead.
    /// </summary>
    public partial class BillEditorWindow : Window
    {
        public class LineRow : INotifyPropertyChanged
        {
            private string _description = string.Empty;
            private decimal _quantity = 1;
            private decimal _unitPrice;
            private int? _accountId;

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

            public decimal Total => Quantity * UnitPrice;

            public event PropertyChangedEventHandler? PropertyChanged;
            private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private readonly Bill? _existing;
        private readonly ObservableCollection<LineRow> _lines = new();
        private System.Collections.Generic.List<Vendor> _vendors = new();
        private bool _loading = true;

        public BillEditorWindow(AccountingDbContext context, PostingService postingService, Bill? existing = null)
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
            _vendors = await _context.Vendors
                .Where(v => v.IsActive)
                .OrderBy(v => v.CompanyName)
                .ToListAsync();
            VendorCombo.ItemsSource = _vendors;

            var expenseAccounts = await _context.Accounts
                .Where(a => a.Type == AccountType.Expense && a.IsActive)
                .OrderBy(a => a.AccountNumber)
                .ToListAsync();
            LineAccountColumn.ItemsSource = expenseAccounts;

            var classes = await _context.TrackingClasses
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .ToListAsync();
            classes.Insert(0, new TrackingClass { Id = 0, Name = "(none)" });
            ClassCombo.ItemsSource = classes;
            ClassCombo.SelectedIndex = 0;

            if (_existing != null)
            {
                TitleText.Text = $"Edit Bill {_existing.BillNumber}";
                VendorCombo.SelectedValue = _existing.VendorId;
                BillNumberBox.Text = _existing.BillNumber;
                BillDatePicker.SelectedDate = _existing.BillDate;
                DueDatePicker.SelectedDate = _existing.DueDate;
                TaxRateBox.Text = _existing.TaxRate.ToString("0.##");
                ReferenceBox.Text = _existing.ReferenceNumber;
                NotesBox.Text = _existing.Notes;

                if (_existing.ClassId.HasValue)
                    ClassCombo.SelectedValue = _existing.ClassId.Value;

                foreach (var line in _existing.BillLines.OrderBy(l => l.LineNumber))
                {
                    var row = new LineRow
                    {
                        Description = line.Description,
                        Quantity = line.Quantity,
                        UnitPrice = line.UnitPrice,
                        AccountId = line.AccountId
                    };
                    row.PropertyChanged += (_, _) => UpdateTotals();
                    _lines.Add(row);
                }
            }
            else
            {
                BillNumberBox.Text = await _postingService.NextBillNumberAsync();
                BillDatePicker.SelectedDate = DateTime.Today;
                DueDatePicker.SelectedDate = DateTime.Today.AddDays(30);
                AddNewLine();
            }

            UpdateTotals();
            _loading = false;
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
            Dispatcher.BeginInvoke(new Action(UpdateTotals), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>Payment terms enforcement: due date follows the vendor's terms.</summary>
        private void VendorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            if (VendorCombo.SelectedValue is int vendorId &&
                BillDatePicker.SelectedDate.HasValue)
            {
                var vendor = _vendors.FirstOrDefault(v => v.Id == vendorId);
                if (vendor != null)
                    DueDatePicker.SelectedDate = QuickBooksClone.Core.Utils.PaymentTermsHelper
                        .GetDueDate(BillDatePicker.SelectedDate.Value, vendor.PaymentTerms);
            }
        }

        private decimal ParseTaxRate()
        {
            return decimal.TryParse(TaxRateBox.Text, out var rate) && rate >= 0 ? rate : 0;
        }

        private void UpdateTotals()
        {
            decimal subtotal = _lines.Sum(l => l.Total);
            decimal tax = subtotal * ParseTaxRate() / 100;
            SubtotalText.Text = subtotal.ToString("C");
            TaxText.Text = tax.ToString("C");
            TotalText.Text = (subtotal + tax).ToString("C");
        }

        private bool Validate(out int vendorId)
        {
            vendorId = 0;
            LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (VendorCombo.SelectedValue is not int selectedVendorId)
            {
                MessageBox.Show("Select a vendor.", "Bill", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (string.IsNullOrWhiteSpace(BillNumberBox.Text))
            {
                MessageBox.Show("Enter a bill number.", "Bill", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (BillDatePicker.SelectedDate == null || DueDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the bill and due dates.", "Bill", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (!_lines.Any(l => l.Total != 0))
            {
                MessageBox.Show("Add at least one line item with an amount.", "Bill", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            vendorId = selectedVendorId;
            return true;
        }

        private Bill BuildBill(int vendorId)
        {
            var bill = _existing ?? new Bill();
            bill.VendorId = vendorId;
            bill.BillNumber = BillNumberBox.Text.Trim();
            bill.BillDate = BillDatePicker.SelectedDate!.Value;
            bill.DueDate = DueDatePicker.SelectedDate!.Value;
            bill.TaxRate = ParseTaxRate();
            bill.ClassId = ClassCombo.SelectedValue is int classId && classId != 0 ? classId : null;
            bill.ReferenceNumber = ReferenceBox.Text;
            bill.Notes = NotesBox.Text;
            bill.ModifiedDate = DateTime.Now;

            bill.BillLines.Clear();
            int lineNo = 1;
            foreach (var row in _lines.Where(l => l.Total != 0 || !string.IsNullOrWhiteSpace(l.Description)))
            {
                bill.BillLines.Add(new BillLine
                {
                    LineNumber = lineNo++,
                    Description = row.Description,
                    Quantity = row.Quantity,
                    UnitPrice = row.UnitPrice,
                    AccountId = row.AccountId
                });
            }

            return bill;
        }

        private async System.Threading.Tasks.Task<bool> IsDuplicateNumberAsync()
        {
            string number = BillNumberBox.Text.Trim();
            int existingId = _existing?.Id ?? 0;
            bool duplicate = await _context.Bills
                .AnyAsync(b => b.BillNumber == number && b.Id != existingId);
            if (duplicate)
                MessageBox.Show($"Bill number '{number}' is already in use. Choose a different number.",
                    "Duplicate Number", MessageBoxButton.OK, MessageBoxImage.Warning);
            return duplicate;
        }

        private async void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            if (!Validate(out int vendorId)) return;
            if (await IsDuplicateNumberAsync()) return;

            try
            {
                var bill = BuildBill(vendorId);
                if (bill.Id == 0)
                    _context.Bills.Add(bill);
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
            if (!Validate(out int vendorId)) return;
            if (await IsDuplicateNumberAsync()) return;

            try
            {
                var bill = BuildBill(vendorId);
                if (bill.Id == 0)
                    _context.Bills.Add(bill);
                await _context.SaveChangesAsync();

                await _postingService.PostBillAsync(bill);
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
