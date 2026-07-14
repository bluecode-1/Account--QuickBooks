using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
using QuickBooksClone.Data;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class VendorsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Vendor> _vendors = new();
        private System.Collections.Generic.List<Vendor> _allVendors = new();
        private Vendor? _selectedVendor;
        private string _filterText = string.Empty;

        public VendorsViewModel(AccountingDbContext context)
        {
            _context = context;
            AddVendorCommand = new RelayCommand(_ => AddVendor());
            DeleteVendorCommand = new AsyncRelayCommand(async _ => await DeleteVendorAsync(), _ => SelectedVendor != null);
            SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
            RunSafe(LoadVendorsAsync);
        }

        public ObservableCollection<Vendor> Vendors
        {
            get => _vendors;
            set => SetProperty(ref _vendors, value);
        }

        public Vendor? SelectedVendor
        {
            get => _selectedVendor;
            set => SetProperty(ref _selectedVendor, value);
        }

        public string FilterText
        {
            get => _filterText;
            set { SetProperty(ref _filterText, value); ApplyFilter(); }
        }

        private void ApplyFilter()
        {
            var filtered = string.IsNullOrWhiteSpace(_filterText)
                ? _allVendors
                : _allVendors.Where(v =>
                    v.CompanyName.Contains(_filterText, StringComparison.OrdinalIgnoreCase) ||
                    v.ContactName.Contains(_filterText, StringComparison.OrdinalIgnoreCase) ||
                    v.Email.Contains(_filterText, StringComparison.OrdinalIgnoreCase) ||
                    v.VendorNumber.Contains(_filterText, StringComparison.OrdinalIgnoreCase)).ToList();
            Vendors = new ObservableCollection<Vendor>(filtered);
        }

        public ICommand AddVendorCommand { get; }
        public ICommand DeleteVendorCommand { get; }
        public ICommand SaveCommand { get; }

        private async Task LoadVendorsAsync()
        {
            _allVendors = await _context.Vendors
                .OrderBy(v => v.CompanyName)
                .ToListAsync();

            ApplyFilter();
        }

        private void AddVendor()
        {
            var newVendor = new Vendor
            {
                VendorNumber = $"VEND{_vendors.Count + 1:D4}",
                CompanyName = "New Vendor",
                IsActive = true
            };

            _context.Vendors.Add(newVendor);
            _context.SaveChanges();

            Vendors.Add(newVendor);
            SelectedVendor = newVendor;
        }

        private async Task DeleteVendorAsync()
        {
            if (SelectedVendor == null) return;

            bool hasBills = await _context.Bills.AnyAsync(b => b.VendorId == SelectedVendor.Id);
            bool hasPayments = await _context.Payments.AnyAsync(p => p.VendorId == SelectedVendor.Id);
            if (hasBills || hasPayments)
            {
                MessageBox.Show(
                    "This vendor has bills or payments and cannot be deleted. Mark it inactive instead.",
                    "Vendors", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Delete vendor '{SelectedVendor.CompanyName}'? This cannot be undone.",
                "Delete Vendor", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            _context.Vendors.Remove(SelectedVendor);
            await _context.SaveChangesAsync();
            Vendors.Remove(SelectedVendor);
        }

        private async Task SaveAsync()
        {
            try
            {
                // Normalize tax IDs to standard U.S. formatting (EIN XX-XXXXXXX, SSN XXX-XX-XXXX)
                foreach (var vendor in Vendors)
                {
                    if (!string.IsNullOrWhiteSpace(vendor.TaxId) && TaxIdFormatter.IsValid(vendor.TaxId))
                        vendor.TaxId = TaxIdFormatter.Format(vendor.TaxId, vendor.TaxIdType);

                    // A 1099 vendor with no form selected defaults to 1099-NEC (contractors)
                    if (vendor.Is1099Vendor && vendor.Form1099Type == Form1099Type.None)
                        vendor.Form1099Type = Form1099Type.NEC;

                    vendor.ModifiedDate = DateTime.Now;
                }

                await _context.SaveChangesAsync();
                await LoadVendorsAsync();

                var missingW9 = Vendors.Where(v => v.Is1099Vendor && !v.W9OnFile).Select(v => v.CompanyName).ToList();
                if (missingW9.Count > 0)
                {
                    MessageBox.Show(
                        "Saved. Reminder - these 1099 vendors have no W-9 on file:\n\n" +
                        string.Join("\n", missingW9),
                        "W-9 Reminder", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
