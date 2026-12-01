using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Security;
using SmartStore.Services.Payments;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class PaymentMethodsController : WebApiEntityController<PaymentMethod, IPaymentService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        // Update permission sufficient here.
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Update)]
        public IActionResult Post([FromBody] PaymentMethod entity)
        {
            var result = Insert(entity, () => Service.InsertPaymentMethod(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] PaymentMethod entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdatePaymentMethod(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<PaymentMethod> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdatePaymentMethod(entity));
            return result;
        }

        public IActionResult Delete(int key)
        {
            return StatusCode((int)HttpStatusCode.Forbidden);
        }
    }
}
