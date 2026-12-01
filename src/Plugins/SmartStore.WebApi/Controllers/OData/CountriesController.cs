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
    public class CountriesController : WebApiEntityController<Country, ICountryService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Create)]
        public IActionResult Post([FromBody] Country entity)
        {
            var result = Insert(entity, () => Service.InsertCountry(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Country entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateCountry(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Country> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateCountry(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteCountry(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.Country.Read)]
        public IActionResult GetStateProvinces(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.StateProvinces));
        }

        #endregion
    }
}
