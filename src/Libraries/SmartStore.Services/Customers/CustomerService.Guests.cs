using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Forums;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Services.Customers
{
    public partial class CustomerService
    {
        public virtual int DeleteGuestCustomers(
            DateTime? registrationFrom,
            DateTime? registrationTo,
            bool onlyWithoutShoppingCart)
        {
            var ctx = _customerRepository.Context;
            var orders = ctx.Set<Order>();
            var contents = ctx.Set<CustomerContent>();
            var privateMessages = ctx.Set<PrivateMessage>();
            var forumPosts = ctx.Set<ForumPost>();
            var forumTopics = ctx.Set<ForumTopic>();
            var cartItems = ctx.Set<ShoppingCartItem>();

            // Guests without orders, content or forum activity.
            var guests = _customerRepository.Table.Where(c =>
                c.Username == null &&
                c.Email == null &&
                !c.IsSystemAccount &&
                !orders.Any(o => o.CustomerId == c.Id) &&
                !contents.Any(cc => cc.CustomerId == c.Id) &&
                !privateMessages.Any(pm => pm.ToCustomerId == c.Id) &&
                !forumPosts.Any(fp => fp.CustomerId == c.Id) &&
                !forumTopics.Any(ft => ft.CustomerId == c.Id));

            if (registrationFrom.HasValue)
            {
                var from = registrationFrom.Value;
                guests = guests.Where(c => from <= c.CreatedOnUtc);
            }
            if (registrationTo.HasValue)
            {
                var to = registrationTo.Value;
                guests = guests.Where(c => to >= c.CreatedOnUtc);
            }
            if (onlyWithoutShoppingCart)
            {
                guests = guests.Where(c => !cartItems.Any(sci => sci.CustomerId == c.Id));
            }

            // Generic attributes have no foreign key to the customer: delete them while the guests can still be found.
            var attributes = ctx.Set<GenericAttribute>()
                .Where(g => g.KeyGroup == "Customer" && guests.Any(c => c.Id == g.EntityId));

            while (attributes.Take(50000).ExecuteDelete() > 0)
            {
            }

            var numberOfDeletedCustomers = 0;
            int numDeleted;
            while ((numDeleted = guests.Take(20000).ExecuteDelete()) > 0)
            {
                numberOfDeletedCustomers += numDeleted;
            }

            return numberOfDeletedCustomers;
        }
    }
}
