using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Security;
using SmartStore.Services.Directory;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class CurrenciesController : WebApiEntityController<Currency, ICurrencyService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Create)]
        public IActionResult Post([FromBody] Currency entity)
        {
            var result = Insert(entity, () => Service.InsertCurrency(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Currency entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateCurrency(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Currency> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateCurrency(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Currency.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteCurrency(entity));
            return result;
        }
    }
}
