using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Creates a tax group from selected jurisdiction rates
    /// (e.g. "Los Angeles, CA" = CA State + LA County + LA City).
    /// </summary>
    public partial class TaxGroupEditorWindow : Window
    {
        public class RateChoice : INotifyPropertyChanged
        {
            private bool _isSelected;

            public TaxRate Rate { get; init; } = null!;

            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
        }

        private readonly AccountingDbContext _context;
        private readonly ObservableCollection<RateChoice> _choices = new();

        public TaxGroupEditorWindow(AccountingDbContext context)
        {
            InitializeComponent();
            _context = context;
            RatesList.ItemsSource = _choices;

            Loaded += async (_, _) =>
            {
                var rates = await _context.TaxRates
                    .Where(r => r.IsActive)
                    .OrderBy(r => r.Jurisdiction)
                    .ThenBy(r => r.Name)
                    .ToListAsync();

                foreach (var rate in rates)
                {
                    var choice = new RateChoice { Rate = rate };
                    choice.PropertyChanged += (_, _) => UpdateTotal();
                    _choices.Add(choice);
                }
            };
        }

        private void UpdateTotal()
        {
            decimal total = _choices.Where(c => c.IsSelected).Sum(c => c.Rate.Rate);
            TotalRateText.Text = $"{total:0.###}%";
        }

        private async void Create_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("Enter a group name.", "Tax Group", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selected = _choices.Where(c => c.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Select at least one tax rate.", "Tax Group", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var group = new TaxGroup { Name = NameBox.Text.Trim() };
                foreach (var choice in selected)
                    group.Components.Add(new TaxGroupComponent { TaxRateId = choice.Rate.Id });

                _context.TaxGroups.Add(group);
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
