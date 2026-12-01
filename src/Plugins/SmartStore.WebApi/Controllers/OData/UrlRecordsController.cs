using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Core.Domain.Seo;
using SmartStore.Services.Seo;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [WebApiAuthenticate]
    [IEEE754Compatible]
    public class UrlRecordsController : WebApiEntityController<UrlRecord, IUrlRecordService>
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
        public IActionResult Post()
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        [WebApiQueryable]
        public IActionResult Put(int key)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        [WebApiQueryable]
        public IActionResult Patch(int key)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        public IActionResult Delete(int key)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }
    }
}
