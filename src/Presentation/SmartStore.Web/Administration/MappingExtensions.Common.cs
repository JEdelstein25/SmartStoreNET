using SmartStore.Admin.Models.Common;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Common;
using SmartStore.Services.Common;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Common models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Address

        public static AddressModel ToModel(this Address entity)
        {
            return MapperFactory.Map<Address, AddressModel>(entity);
        }

        public static AddressModel ToModel(this Address entity, IAddressService addressService)
        {
            var model = MapperFactory.Map<Address, AddressModel>(entity);

            if (addressService != null)
            {
                model.FormattedAddress = addressService.FormatAddress(entity, true);
            }

            return model;
        }

        public static Address ToEntity(this AddressModel model)
        {
            return MapperFactory.Map<AddressModel, Address>(model);
        }

        public static Address ToEntity(this AddressModel model, Address entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
