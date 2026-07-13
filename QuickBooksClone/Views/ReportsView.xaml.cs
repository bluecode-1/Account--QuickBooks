using System.Windows.Controls;
using System.Windows.Data;

namespace QuickBooksClone.Views
{
    public partial class ReportsView : UserControl
    {
        public ReportsView()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Formats auto-generated decimal columns (P&amp;L by Period grid) as currency.
        /// </summary>
        private void PeriodGrid_AutoGeneratingColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            if (e.PropertyType == typeof(decimal) && e.Column is DataGridTextColumn column)
            {
                if (column.Binding is Binding binding)
                    binding.StringFormat = "C";
            }
        }
    }
}
