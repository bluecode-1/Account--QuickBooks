using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace QuickBooksClone.ViewModels
{
    public class RecurringViewModel : ViewModelBase
    {
        private readonly AccountingDbContext _context;
        private readonly RecurringService _recurringService;
        private ObservableCollection<RecurringTemplate> _templates = new();
        private RecurringTemplate? _selectedTemplate;

        public RecurringViewModel(AccountingDbContext context, RecurringService recurringService)
        {
            _context = context;
            _recurringService = recurringService;

            RunDueCommand = new AsyncRelayCommand(async _ => await RunDueAsync());
            ToggleActiveCommand = new AsyncRelayCommand(async _ => await ToggleActiveAsync(), _ => SelectedTemplate != null);
            DeleteCommand = new AsyncRelayCommand(async _ => await DeleteAsync(), _ => SelectedTemplate != null);
            RefreshCommand = new AsyncRelayCommand(async _ => await LoadAsync());

            RunSafe(LoadAsync);
        }

        public ObservableCollection<RecurringTemplate> Templates
        {
            get => _templates;
            set => SetProperty(ref _templates, value);
        }

        public RecurringTemplate? SelectedTemplate
        {
            get => _selectedTemplate;
            set => SetProperty(ref _selectedTemplate, value);
        }

        public ICommand RunDueCommand { get; }
        public ICommand ToggleActiveCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand RefreshCommand { get; }

        private async Task LoadAsync()
        {
            Templates = new ObservableCollection<RecurringTemplate>(
                await _context.RecurringTemplates
                    .OrderBy(t => t.NextRunDate)
                    .ToListAsync());
        }

        private async Task RunDueAsync()
        {
            try
            {
                int created = await _recurringService.ProcessDueTemplatesAsync();
                MessageBox.Show(
                    created > 0
                        ? $"{created} draft document(s) created. Review them on the Invoices/Bills screens."
                        : "Nothing is due to run.",
                    "Recurring Transactions", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Run Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task ToggleActiveAsync()
        {
            if (SelectedTemplate == null) return;
            SelectedTemplate.IsActive = !SelectedTemplate.IsActive;
            await _context.SaveChangesAsync();
            await LoadAsync();
        }

        private async Task DeleteAsync()
        {
            if (SelectedTemplate == null) return;

            var confirm = MessageBox.Show(
                $"Delete recurring schedule '{SelectedTemplate.Name}'? Documents already created are kept.",
                "Delete Schedule", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _context.RecurringTemplates.Remove(SelectedTemplate);
            await _context.SaveChangesAsync();
            await LoadAsync();
        }
    }
}
