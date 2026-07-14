using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Editor for estimates/quotes. Estimates never post to the ledger;
    /// accepted estimates are converted to draft invoices from the list view.
    /// </summary>
    public partial class EstimateEditorWindow : Window
    {
        public class LineRow : INotifyPropertyChanged
        {
            private int? _itemId;
            private string _description = string.Empty;
            private decimal _quantity = 1;
            private decimal _unitPrice;
            private bool _isTaxable = true;

            public int? AccountId { get; set; }

            public int? ItemId
            {
                get => _itemId;
                set { _itemId = value; Notify(nameof(ItemId)); }
            }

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
        private readonly Estimate? _existing;
        private readonly ObservableCollection<LineRow> _lines = new();
        private readonly TaxGroup _noTax = new() { Id = 0, Name = "No Tax" };
        private List<Item> _items = new();

        public EstimateEditorWindow(AccountingDbContext context, Estimate? existing = null)
        {
            InitializeComponent();
            _context = context;
            _existing = existing;

            LinesGrid.ItemsSource = _lines;
            _lines.CollectionChanged += (_, _) => UpdateTotals();

            Loaded += async (_, _) => await LoadAsync();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            CustomerCombo.ItemsSource = await _context.Customers
                .Where(c => c.IsActive).OrderBy(c => c.CompanyName).ToListAsync();

            _items = await _context.Items
                .Where(i => i.IsActive).OrderBy(i => i.Name).ToListAsync();
            ItemColumn.ItemsSource = _items;

            var taxGroups = await _context.TaxGroups
                .Include(g => g.Components).ThenInclude(c => c.TaxRate)
                .Where(g => g.IsActive).OrderBy(g => g.Name).ToListAsync();
            taxGroups.Insert(0, _noTax);
            TaxGroupCombo.ItemsSource = taxGroups;
            TaxGroupCombo.SelectedItem = _noTax;

            if (_existing != null)
            {
                TitleText.Text = $"Edit Estimate {_existing.EstimateNumber}";
                CustomerCombo.SelectedValue = _existing.CustomerId;
                EstimateNumberBox.Text = _existing.EstimateNumber;
                EstimateDatePicker.SelectedDate = _existing.EstimateDate;
                ExpirationDatePicker.SelectedDate = _existing.ExpirationDate;
                NotesBox.Text = _existing.Notes;

                if (_existing.TaxGroupId.HasValue)
                {
                    var match = taxGroups.FirstOrDefault(g => g.Id == _existing.TaxGroupId.Value);
                    if (match != null) TaxGroupCombo.SelectedItem = match;
                }

                foreach (var line in _existing.Lines.OrderBy(l => l.LineNumber))
                    AddRow(new LineRow
                    {
                        ItemId = line.ItemId,
                        Description = line.Description,
                        Quantity = line.Quantity,
                        UnitPrice = line.UnitPrice,
                        AccountId = line.AccountId,
                        IsTaxable = line.IsTaxable
                    });
            }
            else
            {
                EstimateNumberBox.Text = $"EST-{await _context.Estimates.CountAsync() + 1:D4}";
                EstimateDatePicker.SelectedDate = DateTime.Today;
                ExpirationDatePicker.SelectedDate = DateTime.Today.AddDays(30);
                AddRow(new LineRow());
            }

            UpdateTotals();
        }

        private void AddRow(LineRow row)
        {
            row.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName == nameof(LineRow.ItemId) && sender is LineRow changed)
                    ApplyItemDefaults(changed);
                UpdateTotals();
            };
            _lines.Add(row);
        }

        private void ApplyItemDefaults(LineRow row)
        {
            var item = _items.FirstOrDefault(i => i.Id == row.ItemId);
            if (item == null) return;

            row.Description = string.IsNullOrWhiteSpace(item.Description) ? item.Name : item.Description;
            row.UnitPrice = item.SalesPrice;
            row.AccountId = item.IncomeAccountId;
            row.IsTaxable = item.IsTaxable;
        }

        private void AddLine_Click(object sender, RoutedEventArgs e) => AddRow(new LineRow());

        private void RemoveLine_Click(object sender, RoutedEventArgs e)
        {
            if (LinesGrid.SelectedItem is LineRow row)
                _lines.Remove(row);
        }

        private void LinesGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateTotals), System.Windows.Threading.DispatcherPriority.Background);
        }

        private decimal SelectedTaxRate()
            => TaxGroupCombo.SelectedItem is TaxGroup group ? group.TotalRate : 0;

        private void TaxGroupCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateTotals();

        private void UpdateTotals()
        {
            decimal subtotal = _lines.Sum(l => l.Total);
            decimal tax = _lines.Where(l => l.IsTaxable).Sum(l => l.Total) * SelectedTaxRate() / 100;
            SubtotalText.Text = subtotal.ToString("C");
            TaxText.Text = tax.ToString("C");
            TotalText.Text = (subtotal + tax).ToString("C");
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            LinesGrid.CommitEdit(DataGridEditingUnit.Row, true);

            if (CustomerCombo.SelectedValue is not int customerId)
            {
                MessageBox.Show("Select a customer.", "Estimate", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(EstimateNumberBox.Text) ||
                EstimateDatePicker.SelectedDate == null || ExpirationDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Fill in the estimate number and dates.", "Estimate", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!_lines.Any(l => l.Total != 0))
            {
                MessageBox.Show("Add at least one line item with an amount.", "Estimate", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var estimate = _existing ?? new Estimate();
                estimate.CustomerId = customerId;
                estimate.EstimateNumber = EstimateNumberBox.Text.Trim();
                estimate.EstimateDate = EstimateDatePicker.SelectedDate.Value;
                estimate.ExpirationDate = ExpirationDatePicker.SelectedDate.Value;
                estimate.Notes = NotesBox.Text;
                estimate.ModifiedDate = DateTime.Now;

                var selectedGroup = TaxGroupCombo.SelectedItem as TaxGroup;
                estimate.TaxGroupId = selectedGroup != null && selectedGroup.Id != 0 ? selectedGroup.Id : null;
                estimate.TaxRate = SelectedTaxRate();

                estimate.Lines.Clear();
                int lineNo = 1;
                foreach (var row in _lines.Where(l => l.Total != 0 || !string.IsNullOrWhiteSpace(l.Description)))
                {
                    estimate.Lines.Add(new EstimateLine
                    {
                        LineNumber = lineNo++,
                        ItemId = row.ItemId,
                        Description = row.Description,
                        Quantity = row.Quantity,
                        UnitPrice = row.UnitPrice,
                        AccountId = row.AccountId,
                        IsTaxable = row.IsTaxable
                    });
                }

                if (estimate.Id == 0)
                    _context.Estimates.Add(estimate);
                await _context.SaveChangesAsync();
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
