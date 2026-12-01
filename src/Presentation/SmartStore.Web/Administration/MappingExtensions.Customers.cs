using SmartStore.Admin.Models.Customers;
using SmartStore.Core.Domain.Customers;
using SmartStore.ComponentModel;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Customers models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Customers/users/customer roles

        public static CustomerRoleModel ToModel(this CustomerRole entity)
        {
            return MapperFactory.Map<CustomerRole, CustomerRoleModel>(entity);
        }

        public static CustomerRole ToEntity(this CustomerRoleModel model)
        {
            return MapperFactory.Map<CustomerRoleModel, CustomerRole>(model);
        }

        public static CustomerRole ToEntity(this CustomerRoleModel model, CustomerRole entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
