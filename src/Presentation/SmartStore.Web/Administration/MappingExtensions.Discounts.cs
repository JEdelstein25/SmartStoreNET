using SmartStore.Admin.Models.Discounts;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Discounts;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Discounts models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Discounts

        public static DiscountModel ToModel(this Discount entity)
        {
            return MapperFactory.Map<Discount, DiscountModel>(entity);
        }

        public static Discount ToEntity(this DiscountModel model)
        {
            return MapperFactory.Map<DiscountModel, Discount>(model);
        }

        public static Discount ToEntity(this DiscountModel model, Discount entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
