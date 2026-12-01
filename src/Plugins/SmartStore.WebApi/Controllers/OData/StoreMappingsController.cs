using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Stores;
using SmartStore.Services.Stores;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [WebApiAuthenticate]
    [IEEE754Compatible]
    public class StoreMappingsController : WebApiEntityController<StoreMapping, IStoreMappingService>
    {
        [WebApiQueryable]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        public IActionResult Post([FromBody] StoreMapping entity)
        {
            var result = Insert(entity, () => Service.InsertStoreMapping(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Put(int key, [FromBody] StoreMapping entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateStoreMapping(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<StoreMapping> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateStoreMapping(entity));
            return result;
        }

        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteStoreMapping(entity));
            return result;
        }
    }
}
