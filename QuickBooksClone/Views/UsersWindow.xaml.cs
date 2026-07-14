using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Core.Utils;
using QuickBooksClone.Data;
using QuickBooksClone.Licensing;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// User management (Admin only). The number of active users is limited by
    /// the license's MaxUsers (-1 = unlimited).
    /// </summary>
    public partial class UsersWindow : Window
    {
        private readonly AccountingDbContext _context;
        private readonly LicenseInfo? _license;
        private readonly ObservableCollection<User> _users = new();

        public UsersWindow(AccountingDbContext context, LicenseInfo? license)
        {
            InitializeComponent();
            _context = context;
            _license = license;
            UsersGrid.ItemsSource = _users;

            Loaded += async (_, _) =>
            {
                foreach (var user in await _context.Users.OrderBy(u => u.Username).ToListAsync())
                    _users.Add(user);
                UpdateSeatsText();
            };
        }

        private int MaxUsers => _license?.MaxUsers ?? 1;

        private void UpdateSeatsText()
        {
            int active = _users.Count(u => u.IsActive);
            SeatsText.Text = MaxUsers < 0
                ? $"{active} active user(s) - unlimited seats (Enterprise license)"
                : $"{active} of {MaxUsers} licensed seat(s) in use";
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            int active = _users.Count(u => u.IsActive);
            if (MaxUsers >= 0 && active >= MaxUsers)
            {
                MessageBox.Show(
                    $"Your license allows {MaxUsers} active user(s). " +
                    "Deactivate a user or upgrade the license to add more.",
                    "License Seat Limit", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dialog = new UserCredentialWindow("Add User") { Owner = this };
            if (dialog.ShowDialog() != true) return;

            if (_users.Any(u => u.Username.Equals(dialog.Username, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("That username is already in use.", "Users",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var user = new User
            {
                Username = dialog.Username,
                DisplayName = dialog.Username,
                PasswordHash = PasswordHasher.Hash(dialog.Password),
                Role = UserRole.Sales
            };
            _context.Users.Add(user);
            _context.SaveChanges();
            _users.Add(user);
            UpdateSeatsText();
        }

        private void ResetPassword_Click(object sender, RoutedEventArgs e)
        {
            if (UsersGrid.SelectedItem is not User selected)
            {
                MessageBox.Show("Select a user first.", "Users", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dialog = new UserCredentialWindow($"Reset Password - {selected.Username}", selected.Username)
            {
                Owner = this
            };
            if (dialog.ShowDialog() != true) return;

            selected.PasswordHash = PasswordHasher.Hash(dialog.Password);
            _context.SaveChanges();
            MessageBox.Show("Password updated.", "Users", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (UsersGrid.SelectedItem is not User selected) return;

            if (_users.Count(u => u.Role == UserRole.Admin && u.IsActive) <= 1 &&
                selected.Role == UserRole.Admin)
            {
                MessageBox.Show("You cannot delete the last active admin.", "Users",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Delete user '{selected.Username}'? Their audit history is kept.",
                "Delete User", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            _context.Users.Remove(selected);
            _context.SaveChanges();
            _users.Remove(selected);
            UpdateSeatsText();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                UsersGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);

                int active = _users.Count(u => u.IsActive);
                if (MaxUsers >= 0 && active > MaxUsers)
                {
                    MessageBox.Show(
                        $"Your license allows {MaxUsers} active user(s) but {active} are active. " +
                        "Deactivate some before saving.",
                        "License Seat Limit", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!_users.Any(u => u.Role == UserRole.Admin && u.IsActive))
                {
                    MessageBox.Show("At least one active admin is required.", "Users",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _context.SaveChanges();
                UpdateSeatsText();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
