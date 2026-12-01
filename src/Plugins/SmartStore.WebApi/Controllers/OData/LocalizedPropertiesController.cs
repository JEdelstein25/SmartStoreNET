using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Localization;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [WebApiAuthenticate]
    [IEEE754Compatible]
    public class LocalizedPropertiesController : WebApiEntityController<LocalizedProperty, ILocalizedEntityService>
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
        public IActionResult Post([FromBody] LocalizedProperty entity)
        {
            var result = Insert(entity, () => Service.InsertLocalizedProperty(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Put(int key, [FromBody] LocalizedProperty entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateLocalizedProperty(entity));
            return result;
        }

        [WebApiQueryable]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<LocalizedProperty> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateLocalizedProperty(entity));
            return result;
        }

        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteLocalizedProperty(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        public IActionResult GetLanguage(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.Language));
        }

        #endregion
    }
}
