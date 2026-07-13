using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Simple funds transfer between two asset accounts.</summary>
    public partial class TransferWindow : Window
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;

        public TransferWindow(AccountingDbContext context, PostingService postingService)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;

            TransferDatePicker.SelectedDate = DateTime.Today;

            Loaded += async (_, _) =>
            {
                var accounts = await _context.Accounts
                    .Where(a => a.Type == AccountType.Asset && a.IsActive)
                    .OrderBy(a => a.AccountNumber)
                    .ToListAsync();
                FromAccountCombo.ItemsSource = accounts;
                ToAccountCombo.ItemsSource = accounts;
            };
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (FromAccountCombo.SelectedValue is not int fromId ||
                ToAccountCombo.SelectedValue is not int toId)
            {
                MessageBox.Show("Select both accounts.", "Transfer Funds",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (TransferDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the transfer date.", "Transfer Funds",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!decimal.TryParse(AmountBox.Text, out decimal amount) || amount <= 0)
            {
                MessageBox.Show("Enter a valid amount greater than zero.", "Transfer Funds",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var entry = await _postingService.CreateTransferAsync(
                    fromId, toId, TransferDatePicker.SelectedDate.Value, amount, MemoBox.Text);

                MessageBox.Show(
                    $"Transfer of {amount:C} recorded (journal entry {entry.JournalNumber}).",
                    "Transfer Funds", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Transfer Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
