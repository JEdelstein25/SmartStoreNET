using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Security;
using SmartStore.Services.Shipping;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class ShippingMethodsController : WebApiEntityController<ShippingMethod, IShippingService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Create)]
        public IActionResult Post([FromBody] ShippingMethod entity)
        {
            var result = Insert(entity, () => Service.InsertShippingMethod(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] ShippingMethod entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateShippingMethod(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<ShippingMethod> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateShippingMethod(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Shipping.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteShippingMethod(entity));
            return result;
        }
    }
}
