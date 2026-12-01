using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Services.DataExchange;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [WebApiAuthenticate]
    [IEEE754Compatible]
    public class SyncMappingsController : WebApiEntityController<SyncMapping, ISyncMappingService>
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
        public IActionResult Post([FromBody] SyncMapping entity)
        {
            var result = Insert(entity, () => Service.InsertSyncMapping(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Put(int key, [FromBody] SyncMapping entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateSyncMapping(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<SyncMapping> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateSyncMapping(entity));
            return result;
        }

        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteSyncMapping(entity));
            return result;
        }
    }
}
