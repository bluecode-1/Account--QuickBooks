using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Prompts for a name when memorizing the current report configuration.</summary>
    public partial class MemorizeReportWindow : Window
    {
        public string ReportName => NameBox.Text.Trim();

        public MemorizeReportWindow(string suggestedName)
        {
            InitializeComponent();
            NameBox.Text = suggestedName;
            NameBox.SelectAll();
            NameBox.Focus();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("Enter a report name.", "Memorize Report",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
