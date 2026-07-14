using QuickBooksClone.Licensing;
using System.Windows;

namespace QuickBooksClone.Views
{
    public partial class LicenseActivationWindow : Window
    {
        private readonly LicenseManager _licenseManager;

        public LicenseActivationWindow(LicenseManager licenseManager)
        {
            InitializeComponent();
            _licenseManager = licenseManager;

            // Shown so customers can request a hardware-locked license for this machine
            MachineIdText.Text = $"This machine's ID: {MachineIdProvider.GetMachineIdDisplay()}";
        }

        private void ActivateButton_Click(object sender, RoutedEventArgs e)
        {
            string licenseKey = LicenseKeyTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(licenseKey))
            {
                StatusTextBlock.Text = "Please enter a license key";
                StatusTextBlock.Foreground = System.Windows.Media.Brushes.Red;
                return;
            }

            var result = _licenseManager.ActivateLicense(licenseKey);

            if (result.Success)
            {
                StatusTextBlock.Text = result.Message;
                StatusTextBlock.Foreground = System.Windows.Media.Brushes.Green;

                MessageBox.Show(
                    result.Message,
                    "License Activated",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                DialogResult = true;
                Close();
            }
            else
            {
                StatusTextBlock.Text = result.Message;
                StatusTextBlock.Foreground = System.Windows.Media.Brushes.Red;

                MessageBox.Show(
                    result.Message,
                    "License Activation Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
