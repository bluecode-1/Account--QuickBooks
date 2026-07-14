using Microsoft.EntityFrameworkCore;
using QuickBooksClone.Core.Models;
using QuickBooksClone.Data;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace QuickBooksClone.Views
{
    /// <summary>Manage class/location tags for segmented reporting.</summary>
    public partial class ClassesWindow : Window
    {
        private readonly AccountingDbContext _context;
        private readonly ObservableCollection<TrackingClass> _classes = new();

        public ClassesWindow(AccountingDbContext context)
        {
            InitializeComponent();
            _context = context;
            ClassesGrid.ItemsSource = _classes;

            Loaded += async (_, _) =>
            {
                foreach (var trackingClass in await _context.TrackingClasses.OrderBy(c => c.Name).ToListAsync())
                    _classes.Add(trackingClass);
            };
        }

        private async void Add_Click(object sender, RoutedEventArgs e)
        {
            var trackingClass = new TrackingClass { Name = "New Class" };
            _context.TrackingClasses.Add(trackingClass);
            await _context.SaveChangesAsync();
            _classes.Add(trackingClass);
            ClassesGrid.SelectedItem = trackingClass;
        }

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (ClassesGrid.SelectedItem is not TrackingClass selected) return;

            bool inUse = await _context.Invoices.AnyAsync(i => i.ClassId == selected.Id)
                      || await _context.Bills.AnyAsync(b => b.ClassId == selected.Id)
                      || await _context.JournalEntryLines.AnyAsync(l => l.ClassId == selected.Id);
            if (inUse)
            {
                MessageBox.Show(
                    "This class is used on transactions and cannot be deleted. Mark it inactive instead.",
                    "Classes", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _context.TrackingClasses.Remove(selected);
            await _context.SaveChangesAsync();
            _classes.Remove(selected);
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ClassesGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
                await _context.SaveChangesAsync();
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
