using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Security;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class LanguagesController : WebApiEntityController<Language, ILanguageService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Create)]
        public IActionResult Post([FromBody] Language entity)
        {
            var result = Insert(entity, () => Service.InsertLanguage(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Language entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateLanguage(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Language> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateLanguage(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Language.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteLanguage(entity));
            return result;
        }
    }
}
