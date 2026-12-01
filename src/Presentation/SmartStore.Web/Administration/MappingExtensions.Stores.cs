using SmartStore.Admin.Models.Stores;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Stores;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Stores models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Stores

        public static StoreModel ToModel(this Store entity)
        {
            return MapperFactory.Map<Store, StoreModel>(entity);
        }

        public static Store ToEntity(this StoreModel model)
        {
            return MapperFactory.Map<StoreModel, Store>(model);
        }

        public static Store ToEntity(this StoreModel model, Store entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
