using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Security;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.WebApi;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class CustomersController : WebApiEntityController<Customer, ICustomerService>
    {
        private readonly Lazy<IAddressService> _addressService;

        public CustomersController(Lazy<IAddressService> addressService)
        {
            _addressService = addressService;
        }

        protected internal override IQueryable<Customer> GetEntitySet()
        {
            var query =
                from x in this.Repository.Table
                where !x.Deleted
                select x;

            return query;
        }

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

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Create)]
        public IActionResult Post([FromBody] Customer entity)
        {
            var result = Insert(entity, () => Service.InsertCustomer(entity));
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Customer entity)
        {
            var result = await UpdateAsync(entity, key, () =>
            {
                if (entity != null && entity.IsSystemAccount)
                {
                    throw new HttpResponseException(HttpStatusCode.Forbidden);
                }

                Service.UpdateCustomer(entity);
            });
            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Customer> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity =>
            {
                if (entity != null && entity.IsSystemAccount)
                {
                    throw new HttpResponseException(HttpStatusCode.Forbidden);
                }

                Service.UpdateCustomer(entity);
            });
            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity =>
            {
                if (entity != null && entity.IsSystemAccount)
                {
                    throw new HttpResponseException(HttpStatusCode.Forbidden);
                }

                Service.DeleteCustomer(entity);
            });

            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetAddresses(int key, int relatedKey = 0 /*addressId*/)
        {
            var addresses = GetRelatedCollection(key, x => x.Addresses);

            if (relatedKey != 0)
            {
                var address = addresses.FirstOrDefault(x => x.Id == relatedKey);

                return Ok(address);
            }

            return Ok(addresses);
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.EditAddress)]
        public IActionResult PostAddresses(int key, int relatedKey /*addressId*/)
        {
            var entity = GetExpandedEntity(key, x => x.Addresses);
            var address = entity.Addresses.FirstOrDefault(x => x.Id == relatedKey);

            if (address == null)
            {
                // No assignment yet.
                address = _addressService.Value.GetAddressById(relatedKey);
                if (address == null)
                {
                    throw Request.NotFoundException(WebApiGlobal.Error.EntityNotFound.FormatInvariant(relatedKey));
                }

                entity.Addresses.Add(address);
                Service.UpdateCustomer(entity);

                return Created(address);
            }

            return Ok(address);
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.EditAddress)]
        public IActionResult DeleteAddresses(int key, int relatedKey = 0 /*addressId*/)
        {
            var entity = GetExpandedEntity(key, x => x.Addresses);

            if (relatedKey == 0)
            {
                // Remove assignments of all addresses.
                entity.BillingAddress = null;
                entity.ShippingAddress = null;
                entity.Addresses.Clear();
                Service.UpdateCustomer(entity);
            }
            else
            {
                // Remove assignment of certain address.
                var address = _addressService.Value.GetAddressById(relatedKey);
                if (address != null)
                {
                    entity.RemoveAddress(address);
                    Service.UpdateCustomer(entity);
                }
            }

            return StatusCode((int)HttpStatusCode.NoContent);
        }


        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetBillingAddress(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.BillingAddress));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetShippingAddress(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.ShippingAddress));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.Read)]
        public IActionResult GetOrders(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.Orders));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.ReturnRequest.Read)]
        public IActionResult GetReturnRequests(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.ReturnRequests));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Role.Read)]
        public IActionResult GetCustomerRoleMappings(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.CustomerRoleMappings));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Order.Read)]
        public IActionResult GetRewardPointsHistory(int key)
        {
            return Ok(GetRelatedCollection(key, x => x.RewardPointsHistory));
        }

        #endregion
    }
}
