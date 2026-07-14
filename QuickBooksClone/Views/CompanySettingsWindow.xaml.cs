using QuickBooksClone.Core.Utils;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Edits company-wide settings: name, EIN, and fiscal year start month.
    /// </summary>
    public partial class CompanySettingsWindow : Window
    {
        private readonly AccountingDbContext _context;
        private readonly PostingService _postingService;

        public CompanySettingsWindow(AccountingDbContext context, PostingService postingService)
        {
            InitializeComponent();
            _context = context;
            _postingService = postingService;

            FiscalMonthCombo.ItemsSource = Enumerable.Range(1, 12)
                .Select(m => CultureInfo.GetCultureInfo("en-US").DateTimeFormat.GetMonthName(m))
                .ToList();

            Loaded += async (_, _) =>
            {
                var settings = await _postingService.GetSettingsAsync();
                CompanyNameBox.Text = settings.CompanyName;
                EinBox.Text = settings.EIN;
                FiscalMonthCombo.SelectedIndex = Math.Clamp(settings.FiscalYearStartMonth, 1, 12) - 1;
                AddressBox.Text = settings.Address;
                LogoPathBox.Text = settings.LogoPath;
                ClosingDateText.Text = settings.ClosingDate.HasValue
                    ? $"Books are closed through {settings.ClosingDate.Value:d}."
                    : "Books have not been closed yet.";
            };
        }

        private void BrowseLogo_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files (*.*)|*.*"
            };
            if (dialog.ShowDialog() == true)
                LogoPathBox.Text = dialog.FileName;
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(CompanyNameBox.Text))
            {
                MessageBox.Show("Enter the company name.", "Company Settings",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!string.IsNullOrWhiteSpace(EinBox.Text) && !TaxIdFormatter.IsValid(EinBox.Text))
            {
                MessageBox.Show("The EIN must contain exactly 9 digits (formatted as XX-XXXXXXX).",
                    "Company Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var settings = await _postingService.GetSettingsAsync();
                settings.CompanyName = CompanyNameBox.Text.Trim();
                settings.EIN = TaxIdFormatter.FormatEin(EinBox.Text);
                settings.FiscalYearStartMonth = FiscalMonthCombo.SelectedIndex + 1;
                settings.Address = AddressBox.Text;
                settings.LogoPath = LogoPathBox.Text.Trim();
                await _context.SaveChangesAsync();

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
