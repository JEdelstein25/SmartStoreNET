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
    public class ShipmentItemsController : WebApiEntityController<ShipmentItem, IShipmentService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Order.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.EditShipment)]
        public IActionResult Post([FromBody] ShipmentItem entity)
        {
            var result = Insert(entity, () => Service.InsertShipmentItem(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.EditShipment)]
        public async Task<IActionResult> Put(int key, [FromBody] ShipmentItem entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateShipmentItem(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.EditShipment)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<ShipmentItem> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateShipmentItem(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Order.EditShipment)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteShipmentItem(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.Read)]
        public IActionResult GetShipment(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.Shipment));
        }

        #endregion

    }
}
