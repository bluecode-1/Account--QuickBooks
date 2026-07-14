using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Utils;
using QuickBooksClone.Data;
using System;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Sign-in screen shown at startup when user accounts exist.</summary>
    public partial class LoginWindow : Window
    {
        private readonly AccountingDbContext _context;

        public LoginWindow(AccountingDbContext context)
        {
            InitializeComponent();
            _context = context;
            UsernameBox.Focus();
        }

        private async void SignIn_Click(object sender, RoutedEventArgs e)
        {
            string username = UsernameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(username))
            {
                StatusText.Text = "Enter your username.";
                return;
            }

            try
            {
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Username == username && u.IsActive);

                if (user == null || !PasswordHasher.Verify(PasswordBox.Password, user.PasswordHash))
                {
                    StatusText.Text = "Invalid username or password.";
                    PasswordBox.Clear();
                    return;
                }

                user.LastLoginDate = DateTime.Now;
                await _context.SaveChangesAsync();

                CurrentUser.Name = user.Username;
                CurrentUser.Role = user.Role;

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
