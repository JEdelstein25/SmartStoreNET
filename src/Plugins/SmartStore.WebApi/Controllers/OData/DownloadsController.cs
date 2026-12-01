using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Security;
using SmartStore.Services.Media;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class DownloadsController : WebApiEntityController<Download, IDownloadService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Download.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Download.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Media.Download.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Download.Create)]
        public IActionResult Post([FromBody] Download entity)
        {
            var result = Insert(entity, () => Service.InsertDownload(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Download.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Download entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateDownload(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Download.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Download> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateDownload(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Media.Download.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteDownload(entity));
            return result;
        }
    }
}
