using SmartStore.Admin.Models.Directory;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Directory models. MappingExtensions.cs stays excluded until every model it maps is ported,
    /// so a port task moves its models' regions out of it into a MappingExtensions.{ModelFolder}.cs partial like this one.
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Quantity units

        public static QuantityUnitModel ToModel(this QuantityUnit entity)
        {
            return MapperFactory.Map<QuantityUnit, QuantityUnitModel>(entity);
        }

        public static QuantityUnit ToEntity(this QuantityUnitModel model)
        {
            return MapperFactory.Map<QuantityUnitModel, QuantityUnit>(model);
        }

        public static QuantityUnit ToEntity(this QuantityUnitModel model, QuantityUnit entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
