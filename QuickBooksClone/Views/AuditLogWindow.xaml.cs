using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Data;
using System;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Read-only view of the audit trail: who changed what and when.</summary>
    public partial class AuditLogWindow : Window
    {
        private readonly AccountingDbContext _context;

        public AuditLogWindow(AccountingDbContext context)
        {
            InitializeComponent();
            _context = context;

            FromPicker.SelectedDate = DateTime.Today.AddDays(-7);
            ToPicker.SelectedDate = DateTime.Today;

            Loaded += (_, _) => Search_Click(this, new RoutedEventArgs());
        }

        private async void Search_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var from = (FromPicker.SelectedDate ?? DateTime.Today.AddDays(-7)).Date;
                var cutoff = (ToPicker.SelectedDate ?? DateTime.Today).Date.AddDays(1);
                string filter = FilterBox.Text.Trim();

                var query = _context.AuditLogs
                    .Where(l => l.Timestamp >= from && l.Timestamp < cutoff);

                if (!string.IsNullOrWhiteSpace(filter))
                {
                    query = query.Where(l =>
                        l.UserName.Contains(filter) ||
                        l.EntityType.Contains(filter) ||
                        l.Action.Contains(filter) ||
                        l.Details.Contains(filter));
                }

                var logs = await query
                    .OrderByDescending(l => l.Timestamp)
                    .Take(2000)
                    .ToListAsync();

                LogGrid.ItemsSource = logs;
                CountText.Text = $"{logs.Count} entries (max 2,000 shown)";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Audit Log", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
