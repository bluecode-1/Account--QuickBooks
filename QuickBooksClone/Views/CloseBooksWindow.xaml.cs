using QuickBooksClone.Data.Services;
using System;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Period-end close: previews net income, then creates the closing entry
    /// (revenue/expenses into Retained Earnings) and sets the closing-date lock.
    /// </summary>
    public partial class CloseBooksWindow : Window
    {
        private readonly PostingService _postingService;

        public CloseBooksWindow(PostingService postingService)
        {
            InitializeComponent();
            _postingService = postingService;

            // Default to the last day of the previous month
            var today = DateTime.Today;
            ClosingDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 1).AddDays(-1);

            Loaded += async (_, _) =>
            {
                var settings = await _postingService.GetSettingsAsync();
                CurrentLockText.Text = settings.ClosingDate.HasValue
                    ? $"Currently closed through {settings.ClosingDate.Value:d}"
                    : "Books have not been closed yet";
                await RefreshPreviewAsync();
            };
        }

        private async void ClosingDatePicker_SelectedDateChanged(object sender, RoutedEventArgs e)
        {
            if (IsLoaded)
                await RefreshPreviewAsync();
        }

        private async System.Threading.Tasks.Task RefreshPreviewAsync()
        {
            if (ClosingDatePicker.SelectedDate == null) return;

            try
            {
                var (revenue, expenses, netIncome) =
                    await _postingService.GetNetIncomePreviewAsync(ClosingDatePicker.SelectedDate.Value);
                RevenueText.Text = revenue.ToString("C");
                ExpensesText.Text = expenses.ToString("C");
                NetIncomeText.Text = netIncome.ToString("C");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Close Books", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void CloseBooks_Click(object sender, RoutedEventArgs e)
        {
            if (ClosingDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select a closing date.", "Close Books", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var closingDate = ClosingDatePicker.SelectedDate.Value;
            var confirm = MessageBox.Show(
                $"Close the books through {closingDate:d}?\n\n" +
                "All income and expense balances will be moved to Retained Earnings, " +
                "and the period will be permanently locked. This cannot be undone.",
                "Confirm Close",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                var entry = await _postingService.CloseBooksAsync(closingDate);
                MessageBox.Show(
                    entry != null
                        ? $"Books closed through {closingDate:d}.\nClosing entry {entry.JournalNumber} was posted."
                        : $"Books closed through {closingDate:d}.\nNo income or expense balances required a closing entry.",
                    "Books Closed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Close Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
