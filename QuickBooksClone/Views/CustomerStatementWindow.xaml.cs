using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>
    /// Balance-forward customer statement for a date range, printable and
    /// exportable for monthly mailing.
    /// </summary>
    public partial class CustomerStatementWindow : Window
    {
        private readonly AccountingDbContext _context;
        private readonly ReportingService _reportingService;
        private CustomerStatement? _statement;

        public CustomerStatementWindow(AccountingDbContext context, ReportingService reportingService,
            int? preselectedCustomerId = null)
        {
            InitializeComponent();
            _context = context;
            _reportingService = reportingService;

            var today = DateTime.Today;
            StartDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 1);
            EndDatePicker.SelectedDate = today;

            Loaded += async (_, _) =>
            {
                CustomerCombo.ItemsSource = await _context.Customers
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.CompanyName)
                    .ToListAsync();
                if (preselectedCustomerId.HasValue)
                    CustomerCombo.SelectedValue = preselectedCustomerId.Value;
            };
        }

        private async void Generate_Click(object sender, RoutedEventArgs e)
        {
            if (CustomerCombo.SelectedValue is not int customerId)
            {
                MessageBox.Show("Select a customer.", "Statement", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (StartDatePicker.SelectedDate == null || EndDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Select the date range.", "Statement", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _statement = await _reportingService.GetCustomerStatementAsync(
                    customerId, StartDatePicker.SelectedDate.Value, EndDatePicker.SelectedDate.Value);

                RowsGrid.ItemsSource = _statement.Rows;
                OpeningText.Text = _statement.OpeningBalance.ToString("C");
                EndingText.Text = _statement.EndingBalance.ToString("C");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Statement Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private (string Title, string[] Headers, List<object?[]> Rows)? GetExportData()
        {
            if (_statement == null)
            {
                MessageBox.Show("Generate the statement first.", "Statement",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }

            var rows = new List<object?[]>
            {
                new object?[] { StartDatePicker.SelectedDate, "Opening", "Balance forward", null, null, _statement.OpeningBalance }
            };
            rows.AddRange(_statement.Rows.Select(r => new object?[]
                { r.Date, r.Type, r.Number, r.Charge, r.Payment, r.Balance }));
            rows.Add(new object?[] { EndDatePicker.SelectedDate, "Ending", "Balance due", null, null, _statement.EndingBalance });

            return ($"Statement - {_statement.CustomerName}",
                new[] { "Date", "Type", "Number", "Charges", "Payments", "Balance" }, rows);
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            var data = GetExportData();
            if (data == null) return;

            ReportExporter.Print(data.Value.Title,
                $"Statement period {StartDatePicker.SelectedDate:d} - {EndDatePicker.SelectedDate:d}",
                data.Value.Headers, data.Value.Rows);
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            var data = GetExportData();
            if (data == null) return;

            string safeName = string.Join("_", data.Value.Title.Split(System.IO.Path.GetInvalidFileNameChars()));
            ReportExporter.ExportCsv($"{safeName}.csv", data.Value.Headers, data.Value.Rows);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
