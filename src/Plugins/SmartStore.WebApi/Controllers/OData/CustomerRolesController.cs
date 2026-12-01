using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Security;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.WebApi;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class CustomerRolesController : WebApiEntityController<CustomerRole, ICustomerService>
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
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Create)]
        public IActionResult Post([FromBody] CustomerRole entity)
        {
            var result = Insert(entity, () => Service.InsertCustomerRole(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] CustomerRole entity)
        {
            var result = await UpdateAsync(entity, key, () =>
            {
                if (entity != null && entity.IsSystemRole)
                {
                    throw new HttpResponseException(HttpStatusCode.Forbidden);
                }

                Service.UpdateCustomerRole(entity);
            });

            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<CustomerRole> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity =>
            {
                if (entity != null && entity.IsSystemRole)
                {
                    throw new HttpResponseException(HttpStatusCode.Forbidden);
                }

                Service.UpdateCustomerRole(entity);
            });

            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity =>
            {
                if (entity != null && entity.IsSystemRole)
                {
                    throw new HttpResponseException(HttpStatusCode.Forbidden);
                }

                Service.DeleteCustomerRole(entity);
            });

            return result;
        }
    }
}