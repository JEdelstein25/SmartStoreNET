using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Messages;
using SmartStore.Core.Security;
using SmartStore.Services.Messages;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class NewsLetterSubscriptionsController : WebApiEntityController<NewsLetterSubscription, INewsLetterSubscriptionService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        // There is no insert permission because a subscription is always created by customer.
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Update)]
        public IActionResult Post([FromBody] NewsLetterSubscription entity)
        {
            var result = Insert(entity, () =>
            {
                var publishEvent = this.GetQueryStringValue("publishevent", true);

                Service.InsertNewsLetterSubscription(entity, publishEvent);
            });

            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] NewsLetterSubscription entity)
        {
            var result = await UpdateAsync(entity, key, () =>
            {
                var publishEvent = this.GetQueryStringValue("publishevent", true);

                Service.UpdateNewsLetterSubscription(entity, publishEvent);
            });

            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<NewsLetterSubscription> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity =>
            {
                var publishEvent = this.GetQueryStringValue("publishevent", true);

                Service.UpdateNewsLetterSubscription(entity, publishEvent);
            });

            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Promotion.Newsletter.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteNewsLetterSubscription(entity));
            return result;
        }
    }
}