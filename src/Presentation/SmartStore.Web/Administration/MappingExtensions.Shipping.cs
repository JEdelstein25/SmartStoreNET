using SmartStore.Admin.Models.Shipping;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Services.Shipping;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Shipping models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Shipping rate computation method

        public static ShippingRateComputationMethodModel ToModel(this IShippingRateComputationMethod entity)
        {
            return MapperFactory.Map<IShippingRateComputationMethod, ShippingRateComputationMethodModel>(entity);
        }

        #endregion

        #region Shipping methods

        public static ShippingMethodModel ToModel(this ShippingMethod entity)
        {
            return MapperFactory.Map<ShippingMethod, ShippingMethodModel>(entity);
        }

        public static ShippingMethod ToEntity(this ShippingMethodModel model)
        {
            return MapperFactory.Map<ShippingMethodModel, ShippingMethod>(model);
        }

        public static ShippingMethod ToEntity(this ShippingMethodModel model, ShippingMethod entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
