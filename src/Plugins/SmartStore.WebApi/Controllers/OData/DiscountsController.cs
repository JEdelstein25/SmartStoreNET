using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Security;
using SmartStore.Services.Discounts;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class DiscountsController : WebApiEntityController<Discount, IDiscountService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Create)]
        public IActionResult Post([FromBody] Discount entity)
        {
            var result = Insert(entity, () => Service.InsertDiscount(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Discount entity)
        {
            var result = await UpdateAsync(entity, key, () => Service.UpdateDiscount(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Discount> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity => Service.UpdateDiscount(entity));
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Promotion.Discount.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity => Service.DeleteDiscount(entity));
            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Category.Read)]
        public IActionResult GetAppliedToCategories(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.AppliedToCategories));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Manufacturer.Read)]
        public IActionResult GetAppliedToManufacturers(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.AppliedToManufacturers));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Catalog.Product.Read)]
        public IActionResult GetAppliedToProducts(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.AppliedToProducts));
        }

        #endregion
    }
}
