using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Configuration;
using SmartStore.Core.Security;
using SmartStore.Services.Configuration;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class SettingsController : WebApiEntityController<Setting, ISettingService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Create)]
        public IActionResult Post([FromBody] Setting entity)
        {
            var result = Insert(entity, () => Service.InsertSetting(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Setting entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateSetting(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Setting> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateSetting(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Setting.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteSetting(entity));
            return result;
        }
    }
}
