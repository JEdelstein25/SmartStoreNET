using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Security;
using SmartStore.Services.Directory;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;
using SmartStore.WebApi.Models.OData;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class DeliveryTimesController : WebApiEntityController<DeliveryTime, IDeliveryTimeService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Create)]
        public IActionResult Post([FromBody] DeliveryTime entity)
        {
            var result = Insert(entity, () => Service.InsertDeliveryTime(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] DeliveryTime entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateDeliveryTime(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<DeliveryTime> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateDeliveryTime(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.DeliveryTime.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteDeliveryTime(entity));
            return result;
        }

        #region Actions and functions

        /// GET /DeliveryTimes/GetDeliveryDate(Id=123)
        [HttpGet]
        [WebApiAuthenticate]
        // Named as the function parameter: OData routes a function only to an action whose parameter names match it exactly.
        public IActionResult GetDeliveryDate(int Id)
        {
            var deliveryTime = Service.GetDeliveryTimeById(Id);
            if (deliveryTime == null)
            {
                return NotFound();
            }

            var (min, max) = Service.GetDeliveryDate(deliveryTime);

            var result = new SimpleRange<DateTime?>
            {
                Minimum = min,
                Maximum = max
            };

            return Ok(result);
        }

        #endregion
    }
}
