using System.Net;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Security;
using SmartStore.Services.Customers;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class RewardPointsHistoryController : WebApiEntityController<RewardPointsHistory, ICustomerService>
    {
        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult Get(int key)
        {
            return Ok(GetByKey(key));
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetProperty(int key, string propertyName)
        {
            return GetPropertyValue(key, propertyName);
        }

        public IActionResult Post()
        {
            return StatusCode((int)HttpStatusCode.Forbidden);
        }

        public IActionResult Put(int key)
        {
            return StatusCode((int)HttpStatusCode.Forbidden);
        }

        public IActionResult Patch(int key)
        {
            return StatusCode((int)HttpStatusCode.Forbidden);
        }

        public IActionResult Delete(int key)
        {
            return StatusCode((int)HttpStatusCode.Forbidden);
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetUsedWithOrder(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.UsedWithOrder));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetCustomer(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.Customer));
        }

        #endregion
    }
}