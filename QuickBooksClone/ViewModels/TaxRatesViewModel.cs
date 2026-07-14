using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class TaxRatesViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<TaxRate> _taxRates = new();
        private ObservableCollection<TaxGroup> _taxGroups = new();
        private ObservableCollection<Vendor> _vendors = new();
        private TaxRate? _selectedTaxRate;
        private TaxGroup? _selectedTaxGroup;

        public TaxRatesViewModel(AccountingDbContext context)
        {
            _context = context;

            AddRateCommand = new AsyncRelayCommand(async _ => await AddRateAsync());
            DeleteRateCommand = new AsyncRelayCommand(async _ => await DeleteRateAsync(), _ => SelectedTaxRate != null);
            SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
            NewGroupCommand = new RelayCommand(_ => NewGroup());
            DeleteGroupCommand = new AsyncRelayCommand(async _ => await DeleteGroupAsync(), _ => SelectedTaxGroup != null);

            RunSafe(LoadAsync);
        }

        public ObservableCollection<TaxRate> TaxRates
        {
            get => _taxRates;
            set => SetProperty(ref _taxRates, value);
        }

        public ObservableCollection<TaxGroup> TaxGroups
        {
            get => _taxGroups;
            set => SetProperty(ref _taxGroups, value);
        }

        public ObservableCollection<Vendor> Vendors
        {
            get => _vendors;
            set => SetProperty(ref _vendors, value);
        }

        public TaxRate? SelectedTaxRate
        {
            get => _selectedTaxRate;
            set => SetProperty(ref _selectedTaxRate, value);
        }

        public TaxGroup? SelectedTaxGroup
        {
            get => _selectedTaxGroup;
            set => SetProperty(ref _selectedTaxGroup, value);
        }

        public ICommand AddRateCommand { get; }
        public ICommand DeleteRateCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand NewGroupCommand { get; }
        public ICommand DeleteGroupCommand { get; }

        private async Task LoadAsync()
        {
            try
            {
                Vendors = new ObservableCollection<Vendor>(
                    await _context.Vendors.Where(v => v.IsActive).OrderBy(v => v.CompanyName).ToListAsync());

                TaxRates = new ObservableCollection<TaxRate>(
                    await _context.TaxRates.Include(r => r.AgencyVendor).OrderBy(r => r.Name).ToListAsync());

                TaxGroups = new ObservableCollection<TaxGroup>(
                    await _context.TaxGroups
                        .Include(g => g.Components).ThenInclude(c => c.TaxRate)
                        .OrderBy(g => g.Name)
                        .ToListAsync());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Load Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task AddRateAsync()
        {
            var rate = new TaxRate { Name = "New Tax Rate", Jurisdiction = TaxJurisdiction.State, Rate = 0 };
            _context.TaxRates.Add(rate);
            await _context.SaveChangesAsync();
            TaxRates.Add(rate);
            SelectedTaxRate = rate;
        }

        private async Task DeleteRateAsync()
        {
            if (SelectedTaxRate == null) return;

            bool inUse = await _context.TaxGroupComponents.AnyAsync(c => c.TaxRateId == SelectedTaxRate.Id);
            if (inUse)
            {
                MessageBox.Show(
                    "This tax rate is used by a tax group and cannot be deleted. Mark it inactive instead.",
                    "Sales Tax", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _context.TaxRates.Remove(SelectedTaxRate);
            await _context.SaveChangesAsync();
            TaxRates.Remove(SelectedTaxRate);
        }

        private async Task SaveAsync()
        {
            try
            {
                await _context.SaveChangesAsync();
                await LoadAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewGroup()
        {
            var window = new TaxGroupEditorWindow(_context)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                RunSafe(LoadAsync);
        }

        private async Task DeleteGroupAsync()
        {
            if (SelectedTaxGroup == null) return;

            var confirm = MessageBox.Show(
                $"Delete tax group '{SelectedTaxGroup.Name}'? Invoices that used it keep their tax rate snapshot.",
                "Sales Tax", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                _context.TaxGroups.Remove(SelectedTaxGroup);
                await _context.SaveChangesAsync();
                TaxGroups.Remove(SelectedTaxGroup);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Delete Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
