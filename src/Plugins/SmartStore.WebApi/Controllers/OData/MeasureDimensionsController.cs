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
    public class MeasureDimensionsController : WebApiEntityController<MeasureDimension, IMeasureService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Create)]
        public IActionResult Post([FromBody] MeasureDimension entity)
        {
            var result = Insert(entity, () => Service.InsertMeasureDimension(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] MeasureDimension entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateMeasureDimension(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<MeasureDimension> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateMeasureDimension(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Measure.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteMeasureDimension(entity));
            return result;
        }
    }
}
