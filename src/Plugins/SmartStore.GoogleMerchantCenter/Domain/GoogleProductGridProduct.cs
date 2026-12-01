using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.GoogleMerchantCenter.Domain
{
    /// <summary>
    /// The columns of the core Product table the admin grid reads. Read-only: the plugin context maps it as a view.
    /// </summary>
    public class GoogleProductGridProduct : BaseEntity
    {
        public string Name { get; set; }
        public string Sku { get; set; }
        public int ProductTypeId { get; set; }
        public bool Deleted { get; set; }
        public ProductVisibility Visibility { get; set; }
    }
}
