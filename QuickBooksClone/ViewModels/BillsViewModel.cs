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
    public class BillsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;
        private ObservableCollection<Bill> _bills = new();
        private Bill? _selectedBill;

        public BillsViewModel(AccountingDbContext context, PostingService postingService)
        {
            _context = context;
            _postingService = postingService;

            NewBillCommand = new RelayCommand(_ => NewBill());
            EditBillCommand = new RelayCommand(_ => EditBill(),
                _ => SelectedBill?.Status == BillStatus.Draft);
            PostBillCommand = new RelayCommand(async _ => await PostBillAsync(),
                _ => SelectedBill?.Status == BillStatus.Draft);
            PayBillsCommand = new RelayCommand(_ => PayBills());
            VoidBillCommand = new RelayCommand(async _ => await VoidBillAsync(),
                _ => SelectedBill != null
                     && SelectedBill.Status != BillStatus.Draft
                     && SelectedBill.Status != BillStatus.Void);
            DeleteDraftCommand = new RelayCommand(async _ => await DeleteDraftAsync(),
                _ => SelectedBill?.Status == BillStatus.Draft);
            MakeRecurringCommand = new RelayCommand(_ => MakeRecurring(), _ => SelectedBill != null);
            RefreshCommand = new RelayCommand(async _ => await LoadBillsAsync());

            _ = LoadBillsAsync();
        }

        public ObservableCollection<Bill> Bills
        {
            get => _bills;
            set => SetProperty(ref _bills, value);
        }

        public Bill? SelectedBill
        {
            get => _selectedBill;
            set => SetProperty(ref _selectedBill, value);
        }

        public ICommand NewBillCommand { get; }
        public ICommand EditBillCommand { get; }
        public ICommand PostBillCommand { get; }
        public ICommand PayBillsCommand { get; }
        public ICommand VoidBillCommand { get; }
        public ICommand DeleteDraftCommand { get; }
        public ICommand MakeRecurringCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadBillsAsync()
        {
            try
            {
                var bills = await _context.Bills
                    .Include(b => b.Vendor)
                    .Include(b => b.BillLines)
                    .OrderByDescending(b => b.BillDate)
                    .ThenByDescending(b => b.Id)
                    .ToListAsync();

                Bills = new ObservableCollection<Bill>(bills);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Load Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NewBill()
        {
            var window = new BillEditorWindow(_context, _postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                _ = LoadBillsAsync();
        }

        private void EditBill()
        {
            if (SelectedBill == null) return;

            var window = new BillEditorWindow(_context, _postingService, SelectedBill)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                _ = LoadBillsAsync();
        }

        private async Task PostBillAsync()
        {
            if (SelectedBill == null) return;

            var confirm = MessageBox.Show(
                $"Post bill {SelectedBill.BillNumber} for {SelectedBill.Total:C} to the general ledger?",
                "Post Bill", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                await _postingService.PostBillAsync(SelectedBill);
                await LoadBillsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Post Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PayBills()
        {
            var window = new PayBillsWindow(_context, _postingService)
            {
                Owner = Application.Current.MainWindow
            };
            if (window.ShowDialog() == true)
                _ = LoadBillsAsync();
        }

        private async Task VoidBillAsync()
        {
            if (SelectedBill == null) return;

            var confirm = MessageBox.Show(
                $"Void bill {SelectedBill.BillNumber}?\n\n" +
                "A reversing journal entry will be posted. The bill itself is kept for the audit trail.",
                "Void Bill", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                await _postingService.VoidBillAsync(SelectedBill, "Voided by user");
                await LoadBillsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Void Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MakeRecurring()
        {
            if (SelectedBill == null) return;

            var window = new MakeRecurringWindow(
                _context,
                Core.Models.RecurringDocType.Bill,
                SelectedBill.Id,
                $"Monthly - {SelectedBill.Vendor.CompanyName} ({SelectedBill.BillNumber})")
            {
                Owner = Application.Current.MainWindow
            };
            window.ShowDialog();
        }

        private async Task DeleteDraftAsync()
        {
            if (SelectedBill == null || SelectedBill.Status != BillStatus.Draft) return;

            var confirm = MessageBox.Show(
                $"Delete draft bill {SelectedBill.BillNumber}? Drafts are not posted, so no ledger impact.",
                "Delete Draft", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                _context.Bills.Remove(SelectedBill);
                await _context.SaveChangesAsync();
                await LoadBillsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Delete Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
