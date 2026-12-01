using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Deltas;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Events;
using SmartStore.Core.Security;
using SmartStore.Services.Common;
using SmartStore.Services.Orders;
using SmartStore.Web.Framework.WebApi;
using SmartStore.WebApi.Infrastructure;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.WebApi.Controllers.OData
{
    [IEEE754Compatible]
    public class AddressesController : WebApiEntityController<Address, IAddressService>
    {
        private readonly Lazy<IRepository<Order>> _orderRepository;
        private readonly Lazy<IEventPublisher> _eventPublisher;

        public AddressesController(
            Lazy<IRepository<Order>> orderRepository,
            Lazy<IEventPublisher> eventPublisher)
        {
            _orderRepository = orderRepository;
            _eventPublisher = eventPublisher;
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
        public IActionResult Post([FromBody] Address entity)
        {
            var result = Insert(entity, () =>
            {
                Service.InsertAddress(entity);
                PublishOrderUpdated(entity.Id);
            });

            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Update)]
        public async Task<IActionResult> Put(int key, [FromBody] Address entity)
        {
            var result = await UpdateAsync(entity, key, () =>
            {
                Service.UpdateAddress(entity);
                PublishOrderUpdated(entity.Id);
            });

            return result;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Update)]
        public async Task<IActionResult> Patch(int key, [FromBody] Delta<Address> model)
        {
            var result = await PartiallyUpdateAsync(key, model, entity =>
            {
                Service.UpdateAddress(entity);
                PublishOrderUpdated(entity.Id);
            });

            return result;
        }

        [WebApiAuthenticate(Permission = Permissions.Customer.Delete)]
        public async Task<IActionResult> Delete(int key)
        {
            var result = await DeleteAsync(key, entity =>
            {
                var entityId = entity?.Id ?? 0;

                Service.DeleteAddress(entity);
                PublishOrderUpdated(entityId);
            });

            return result;
        }

        #region Navigation properties

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetCountry(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.Country));
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Customer.Read)]
        public IActionResult GetStateProvince(int key)
        {
            return Ok(GetRelatedEntity(key, x => x.StateProvince));
        }

        #endregion

        private void PublishOrderUpdated(int addressId)
        {
            if (addressId == 0)
            {
                return;
            }

            this.ProcessEntity(() =>
            {
                var orders = _orderRepository.Value.TableUntracked
                    .Where(x => x.BillingAddressId == addressId || x.ShippingAddressId == addressId)
                    .ToList();

                foreach (var order in orders)
                {
                    _eventPublisher.Value.PublishOrderUpdated(order);
                }
            });
        }
    }
}
