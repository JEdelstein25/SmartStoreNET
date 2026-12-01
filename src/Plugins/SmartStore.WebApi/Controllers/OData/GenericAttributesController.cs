using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Common;
using SmartStore.Services.Common;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [WebApiAuthenticate]
    [IEEE754Compatible]
    public class GenericAttributesController : WebApiEntityController<GenericAttribute, IGenericAttributeService>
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
        public IActionResult Post([FromBody] GenericAttribute entity)
        {
            var result = Insert(entity, () => Service.InsertAttribute(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Put(int key, [FromBody] GenericAttribute entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateAttribute(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<GenericAttribute> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateAttribute(entity));
            return result;
        }

        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteAttribute(entity));
            return result;
        }
    }
}
