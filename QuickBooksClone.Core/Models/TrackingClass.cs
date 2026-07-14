namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A class/location tag for segmenting transactions (department, store,
    /// product line) - drives the P&amp;L by Class report.
    /// </summary>
    public class TrackingClass
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }
}
