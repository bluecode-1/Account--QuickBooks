using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using System;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Creates a recurring schedule from an existing invoice or bill.</summary>
    public partial class MakeRecurringWindow : Window
    {
        private readonly AccountingDbContext _context;
        private readonly RecurringDocType _docType;
        private readonly int _sourceDocumentId;

        public MakeRecurringWindow(AccountingDbContext context, RecurringDocType docType,
            int sourceDocumentId, string defaultName)
        {
            InitializeComponent();
            _context = context;
            _docType = docType;
            _sourceDocumentId = sourceDocumentId;

            NameBox.Text = defaultName;
            FrequencyCombo.ItemsSource = Enum.GetValues(typeof(RecurrenceFrequency));
            FrequencyCombo.SelectedItem = RecurrenceFrequency.Monthly;
            NextRunPicker.SelectedDate = DateTime.Today.AddMonths(1);
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("Enter a schedule name.", "Make Recurring",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (NextRunPicker.SelectedDate == null)
            {
                MessageBox.Show("Select the next run date.", "Make Recurring",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _context.RecurringTemplates.Add(new RecurringTemplate
                {
                    Name = NameBox.Text.Trim(),
                    DocType = _docType,
                    SourceDocumentId = _sourceDocumentId,
                    Frequency = (RecurrenceFrequency)(FrequencyCombo.SelectedItem ?? RecurrenceFrequency.Monthly),
                    NextRunDate = NextRunPicker.SelectedDate.Value,
                    EndDate = EndDatePicker.SelectedDate
                });
                await _context.SaveChangesAsync();

                MessageBox.Show("Recurring schedule saved. Manage it on the Recurring screen.",
                    "Make Recurring", MessageBoxButton.OK, MessageBoxImage.Information);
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
