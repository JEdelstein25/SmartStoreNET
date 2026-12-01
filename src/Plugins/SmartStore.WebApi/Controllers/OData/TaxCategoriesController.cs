using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Tax;
using SmartStore.Core.Security;
using SmartStore.Services.Tax;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class TaxCategoriesController : WebApiEntityController<TaxCategory, ITaxCategoryService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Create)]
        public IActionResult Post([FromBody] TaxCategory entity)
        {
            var result = Insert(entity, () => Service.InsertTaxCategory(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] TaxCategory entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateTaxCategory(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<TaxCategory> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateTaxCategory(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Tax.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteTaxCategory(entity));
            return result;
        }
    }
}
