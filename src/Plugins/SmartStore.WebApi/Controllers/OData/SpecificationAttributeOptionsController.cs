using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Security;
using SmartStore.Services.Catalog;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class SpecificationAttributeOptionsController : WebApiEntityController<SpecificationAttributeOption, ISpecificationAttributeService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.EditOption)]
        public IActionResult Post([FromBody] SpecificationAttributeOption entity)
        {
            var result = Insert(entity, () => Service.InsertSpecificationAttributeOption(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.EditOption)]
        public async Task<IActionResult> Put(int key, [FromBody] SpecificationAttributeOption entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateSpecificationAttributeOption(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.EditOption)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<SpecificationAttributeOption> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateSpecificationAttributeOption(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.EditOption)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteSpecificationAttributeOption(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Attribute.Read)]
        public IActionResult GetSpecificationAttribute(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.SpecificationAttribute));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Product.Read)]
        public IActionResult GetProductSpecificationAttributes(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.ProductSpecificationAttributes));
        }

        #endregion
    }
}
