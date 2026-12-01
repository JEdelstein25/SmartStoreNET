using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Security;
using SmartStore.Services.Customers;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class CustomerRoleMappingsController : WebApiEntityController<CustomerRoleMapping, ICustomerService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.EditRole)]
        public IActionResult Post([FromBody] CustomerRoleMapping entity)
        {
            var result = Insert(entity, () => Service.InsertCustomerRoleMapping(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.EditRole)]
        public async Task<IActionResult> Put(int key, [FromBody] CustomerRoleMapping entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateCustomerRoleMapping(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.EditRole)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<CustomerRoleMapping> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateCustomerRoleMapping(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.EditRole)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteCustomerRoleMapping(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetCustomer(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.Customer));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Read)]
        public IActionResult GetCustomerRole(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.CustomerRole));
        }

        #endregion
    }
}