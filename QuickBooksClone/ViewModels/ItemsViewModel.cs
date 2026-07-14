using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class ItemsViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private ObservableCollection<Item> _items = new();
        private ObservableCollection<Account> _incomeAccounts = new();
        private Item? _selectedItem;

        public ItemsViewModel(AccountingDbContext context)
        {
            _context = context;
            AddItemCommand = new AsyncRelayCommand(async _ => await AddItemAsync());
            DeleteItemCommand = new AsyncRelayCommand(async _ => await DeleteItemAsync(), _ => SelectedItem != null);
            SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
            RunSafe(LoadAsync);
        }

        public ObservableCollection<Item> Items
        {
            get => _items;
            set => SetProperty(ref _items, value);
        }

        public ObservableCollection<Account> IncomeAccounts
        {
            get => _incomeAccounts;
            set => SetProperty(ref _incomeAccounts, value);
        }

        public Item? SelectedItem
        {
            get => _selectedItem;
            set => SetProperty(ref _selectedItem, value);
        }

        public ICommand AddItemCommand { get; }
        public ICommand DeleteItemCommand { get; }
        public ICommand SaveCommand { get; }

        private async Task LoadAsync()
        {
            IncomeAccounts = new ObservableCollection<Account>(
                await _context.Accounts
                    .Where(a => a.Type == AccountType.Revenue && a.IsActive)
                    .OrderBy(a => a.AccountNumber)
                    .ToListAsync());

            Items = new ObservableCollection<Item>(
                await _context.Items.OrderBy(i => i.Name).ToListAsync());
        }

        private async Task AddItemAsync()
        {
            var defaultIncome = IncomeAccounts.FirstOrDefault();
            var item = new Item
            {
                Name = "New Item",
                Type = ItemType.Service,
                IncomeAccountId = defaultIncome?.Id
            };
            _context.Items.Add(item);
            await _context.SaveChangesAsync();
            Items.Add(item);
            SelectedItem = item;
        }

        private async Task DeleteItemAsync()
        {
            if (SelectedItem == null) return;

            bool inUse = await _context.InvoiceLines.AnyAsync(l => l.ItemId == SelectedItem.Id)
                      || await _context.EstimateLines.AnyAsync(l => l.ItemId == SelectedItem.Id);
            if (inUse)
            {
                MessageBox.Show(
                    "This item is used on invoices or estimates and cannot be deleted. Mark it inactive instead.",
                    "Products & Services", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Delete item '{SelectedItem.Name}'? This cannot be undone.",
                "Delete Item", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            _context.Items.Remove(SelectedItem);
            await _context.SaveChangesAsync();
            Items.Remove(SelectedItem);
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
    }
}
