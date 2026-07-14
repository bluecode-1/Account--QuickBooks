using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Prompts for a username and password (add user / reset password).</summary>
    public partial class UserCredentialWindow : Window
    {
        public string Username => UsernameBox.Text.Trim();
        public string Password => PasswordBox.Password;

        public UserCredentialWindow(string title, string? fixedUsername = null)
        {
            InitializeComponent();
            TitleText.Text = title;
            Title = title;

            if (fixedUsername != null)
            {
                UsernameBox.Text = fixedUsername;
                UsernameBox.IsEnabled = false;
                PasswordBox.Focus();
            }
            else
            {
                UsernameBox.Focus();
            }
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(Username))
            {
                StatusText.Text = "Enter a username.";
                return;
            }
            if (PasswordBox.Password.Length < 6)
            {
                StatusText.Text = "The password must be at least 6 characters.";
                return;
            }
            if (PasswordBox.Password != ConfirmBox.Password)
            {
                StatusText.Text = "The passwords do not match.";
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
