using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Linq;

namespace QuickBooksClone.ViewModels
{
    public class VendorsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Vendor> _vendors = new();
        private Vendor? _selectedVendor;

        public VendorsViewModel(AccountingDbContext context)
        {
            _context = context;
            AddVendorCommand = new RelayCommand(_ => AddVendor());
            DeleteVendorCommand = new RelayCommand(_ => DeleteVendor(), _ => SelectedVendor != null);
            _ = LoadVendorsAsync();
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

        public ICommand AddVendorCommand { get; }
        public ICommand DeleteVendorCommand { get; }

        private async Task LoadVendorsAsync()
        {
            var vendors = await _context.Vendors
                .OrderBy(v => v.CompanyName)
                .ToListAsync();

            Vendors = new ObservableCollection<Vendor>(vendors);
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

        private void DeleteVendor()
        {
            if (SelectedVendor != null)
            {
                _context.Vendors.Remove(SelectedVendor);
                _context.SaveChanges();
                Vendors.Remove(SelectedVendor);
            }
        }
    }
}
