namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A reusable product or service sold to customers: default description,
    /// price, income account, and taxability for invoice/estimate lines.
    /// </summary>
    public class Item
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ItemType Type { get; set; } = ItemType.Service;
        public decimal SalesPrice { get; set; }
        public int? IncomeAccountId { get; set; }
        public Account? IncomeAccount { get; set; }
        public bool IsTaxable { get; set; } = true;
        public bool IsActive { get; set; } = true;
    }

    public enum ItemType
    {
        Service,
        Product,
        NonInventory,
        Discount,
        Other
    }
}
