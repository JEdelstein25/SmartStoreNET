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
    public class ProductAttributeOptionsSetsController : WebApiEntityController<ProductAttributeOptionsSet, IProductAttributeService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.EditSet)]
        public IActionResult Post([FromBody] ProductAttributeOptionsSet entity)
        {
            var result = Insert(entity, () => Service.InsertProductAttributeOptionsSet(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.EditSet)]
        public async Task<IActionResult> Put(int key, [FromBody] ProductAttributeOptionsSet entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateProductAttributeOptionsSet(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.EditSet)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<ProductAttributeOptionsSet> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateProductAttributeOptionsSet(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.EditSet)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteProductAttributeOptionsSet(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.Read)]
        public IActionResult GetProductAttribute(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.ProductAttribute));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Variant.Read)]
        public IActionResult GetProductAttributeOptions(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.ProductAttributeOptions));
        }

        #endregion
    }
}
