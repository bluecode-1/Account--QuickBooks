using System.Collections.Generic;
using System.Linq;

namespace QuickBooksClone.Core.Models
{
    /// <summary>
    /// A single sales tax rate for one jurisdiction (state, county, city, or
    /// special district). Each rate can point at the tax agency (a vendor)
    /// the collected tax is remitted to.
    /// </summary>
    public class TaxRate
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;          // e.g. "CA State", "Los Angeles County"
        public TaxJurisdiction Jurisdiction { get; set; } = TaxJurisdiction.State;
        public decimal Rate { get; set; }                          // percent, e.g. 7.25

        /// <summary>The tax agency this tax is remitted to (a vendor, e.g. "CA Dept of Tax and Fee Administration").</summary>
        public int? AgencyVendorId { get; set; }
        public Vendor? AgencyVendor { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public enum TaxJurisdiction
    {
        State,
        County,
        City,
        District
    }

    /// <summary>
    /// A combined sales tax applied to invoices - the sum of its component
    /// jurisdiction rates (e.g. "Los Angeles, CA 9.5%" = state + county + city).
    /// </summary>
    public class TaxGroup
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;           // e.g. "Los Angeles, CA"
        public bool IsActive { get; set; } = true;

        public ICollection<TaxGroupComponent> Components { get; set; } = new List<TaxGroupComponent>();

        public decimal TotalRate => Components.Sum(c => c.TaxRate?.Rate ?? 0);

        public string DisplayName => $"{Name} ({TotalRate:0.###}%)";
    }

    public class TaxGroupComponent
    {
        public int Id { get; set; }
        public int TaxGroupId { get; set; }
        public TaxGroup TaxGroup { get; set; } = null!;
        public int TaxRateId { get; set; }
        public TaxRate TaxRate { get; set; } = null!;
    }
}
