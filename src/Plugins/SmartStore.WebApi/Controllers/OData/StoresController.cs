using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Security;
using SmartStore.Services.Stores;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class StoresController : WebApiEntityController<Store, IStoreService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Create)]
        public IActionResult Post([FromBody] Store entity)
        {
            var result = Insert(entity, () => Service.InsertStore(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Store entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateStore(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Store> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateStore(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Store.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteStore(entity));
            return result;
        }
    }
}
