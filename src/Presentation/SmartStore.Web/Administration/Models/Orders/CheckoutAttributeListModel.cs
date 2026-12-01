using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Admin.Models.Orders
{
    public class CheckoutAttributeListModel : ModelBase
    {
        public bool IsSingleStoreMode { get; set; }
        public int GridPageSize { get; set; }

        public IList<SelectListItem> AvailableStores { get; set; }
    }
}