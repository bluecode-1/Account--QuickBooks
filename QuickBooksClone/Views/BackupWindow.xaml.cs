using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using QuickBooksClone.Data;
using System;
using System.IO;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// One-click database backup (SQLite VACUUM INTO for a consistent copy
    /// while the app is running) and staged restore (applied at next startup).
    /// </summary>
    public partial class BackupWindow : Window
    {
        public const string DatabaseFile = "accounting.db";
        public const string RestorePendingFile = "restore_pending.db";

        private readonly AccountingDbContext _context;

        public BackupWindow(AccountingDbContext context)
        {
            InitializeComponent();
            _context = context;
        }

        private void Backup_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "Company backup (*.db)|*.db",
                FileName = $"accounting_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                if (File.Exists(dialog.FileName))
                    File.Delete(dialog.FileName);

                // VACUUM INTO writes a consistent snapshot even with open connections
                string escaped = dialog.FileName.Replace("'", "''");
                _context.Database.ExecuteSqlRaw($"VACUUM INTO '{escaped}'");

                MessageBox.Show($"Backup saved to:\n{dialog.FileName}", "Backup Complete",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Backup Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Restore_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Company backup (*.db)|*.db|All files (*.*)|*.*"
            };
            if (dialog.ShowDialog() != true) return;

            var confirm = MessageBox.Show(
                "Restoring will REPLACE the current company file with the selected backup " +
                "the next time the application starts.\n\nContinue?",
                "Confirm Restore", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                File.Copy(dialog.FileName, RestorePendingFile, overwrite: true);

                MessageBox.Show(
                    "Restore staged. Close and reopen the application to complete it.\n" +
                    "(A safety copy of the current file will be kept as accounting_pre_restore.db.)",
                    "Restore Staged", MessageBoxButton.OK, MessageBoxImage.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Restore Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
