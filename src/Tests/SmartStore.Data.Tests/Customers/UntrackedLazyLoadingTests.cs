using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Data.Tests.Customers
{
    /// <summary>
    /// Customer.GetFullName (SmartStore.Services) reads BillingAddress, then ShippingAddress, then Addresses lazily,
    /// also on customers from untracked queries (#256). BillingAddress and ShippingAddress have shadow foreign keys,
    /// which EF Core alone cannot lazy-load on untracked entities.
    /// </summary>
    [TestFixture]
    public class UntrackedLazyLoadingTests : PersistenceTest
    {
        private int SeedCustomer(bool withBillingAddress)
        {
            var billing = new Address { FirstName = "Ada", LastName = "Lovelace", Email = "ada@example.com", CreatedOnUtc = DateTime.UtcNow };
            var other = new Address { FirstName = "Charles", LastName = "Babbage", Email = "charles@example.com", CreatedOnUtc = DateTime.UtcNow };
            var customer = new Customer
            {
                Username = "customer-" + Guid.NewGuid().ToString("N")[..8],
                CustomerGuid = Guid.NewGuid(),
                CreatedOnUtc = DateTime.UtcNow,
                LastActivityDateUtc = DateTime.UtcNow
            };

            if (withBillingAddress)
            {
                customer.BillingAddress = billing;
                customer.Addresses.Add(billing);
            }

            customer.Addresses.Add(other);

            context.Set<Customer>().Add(customer);
            context.SaveChanges();
            ReloadContext();
            return customer.Id;
        }

        private static void AssertNavigations(Customer customer, bool withBillingAddress)
        {
            Assert.That(customer.GetType(), Is.Not.EqualTo(typeof(Customer)), "Untracked queries return proxies");
            Assert.That(customer.BillingAddress?.LastName, Is.EqualTo(withBillingAddress ? "Lovelace" : null));
            Assert.That(customer.ShippingAddress, Is.Null);
            Assert.That(customer.Addresses.Select(x => x.LastName),
                Is.EquivalentTo(withBillingAddress ? new[] { "Lovelace", "Babbage" } : new[] { "Babbage" }));

            // Loaded once: the loaded address is kept, not queried again.
            if (withBillingAddress)
            {
                Assert.That(customer.BillingAddress, Is.SameAs(customer.BillingAddress));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TableUntracked_customer_lazy_loads_addresses(bool withBillingAddress)
        {
            var id = SeedCustomer(withBillingAddress);
            var customer = new EfRepository<Customer>(context).TableUntracked.Single(x => x.Id == id);

            AssertNavigations(customer, withBillingAddress);
            Assert.That(context.ChangeTracker.Entries().Count(), Is.EqualTo(0), "Lazy loading keeps untracked entities untracked");
        }

        [Test]
        public void ForceNoTracking_customer_lazy_loads_addresses()
        {
            var id = SeedCustomer(true);
            context.ForceNoTracking = true;
            var customer = new EfRepository<Customer>(context).Table.Single(x => x.Id == id);

            AssertNavigations(customer, true);
        }

        [Test]
        public void AsNoTracking_customer_lazy_loads_addresses()
        {
            var id = SeedCustomer(true);
            var customer = context.Set<Customer>().AsNoTracking().Single(x => x.Id == id);

            AssertNavigations(customer, true);
        }

        [Test]
        public async Task Untracked_customer_lazy_loads_addresses_after_async_query()
        {
            var id = SeedCustomer(true);
            var customer = await new EfRepository<Customer>(context).TableUntracked.SingleAsync(x => x.Id == id);

            AssertNavigations(customer, true);
        }

        [Test]
        public void Tracked_customer_still_lazy_loads_addresses()
        {
            var id = SeedCustomer(true);
            var customer = new EfRepository<Customer>(context).Table.Single(x => x.Id == id);

            AssertNavigations(customer, true);
            Assert.That(context.Entry(customer.BillingAddress).State, Is.EqualTo(EntityState.Unchanged));
        }

        [Test]
        public void Disabled_lazy_loading_leaves_navigations_unloaded()
        {
            var id = SeedCustomer(true);
            context.LazyLoadingEnabled = false;
            var customer = new EfRepository<Customer>(context).TableUntracked.Single(x => x.Id == id);

            Assert.That(customer.BillingAddress, Is.Null);
            Assert.That(customer.Addresses, Is.Empty);
        }

        [Test]
        public void Untracked_reward_points_lazy_load_order_over_shadow_key()
        {
            // RewardPointsHistory.UsedWithOrder is a one-to-one over the shadow key UsedWithOrder_Id.
            var order = new Order
            {
                OrderGuid = Guid.NewGuid(),
                Customer = new Customer { CustomerGuid = Guid.NewGuid(), CreatedOnUtc = DateTime.UtcNow, LastActivityDateUtc = DateTime.UtcNow },
                BillingAddress = new Address { FirstName = "Ada", CreatedOnUtc = DateTime.UtcNow },
                CreatedOnUtc = DateTime.UtcNow,
                UpdatedOnUtc = DateTime.UtcNow
            };
            var history = new RewardPointsHistory { Customer = order.Customer, UsedWithOrder = order, Points = -10, CreatedOnUtc = DateTime.UtcNow };
            context.Set<RewardPointsHistory>().Add(history);
            context.SaveChanges();
            ReloadContext();

            var fromDb = new EfRepository<RewardPointsHistory>(context).TableUntracked.Single(x => x.Id == history.Id);
            Assert.That(fromDb.UsedWithOrder?.OrderGuid, Is.EqualTo(order.OrderGuid));

            // The principal side of the same relationship, which EF Core loads itself.
            var orderFromDb = new EfRepository<Order>(context).TableUntracked.Single(x => x.Id == order.Id);
            Assert.That(orderFromDb.RedeemedRewardPointsEntry?.Points, Is.EqualTo(-10));
        }

        [Test]
        public void Lazy_loading_after_the_context_is_disposed_throws()
        {
            var id = SeedCustomer(true);
            var untracked = new EfRepository<Customer>(context).TableUntracked.Single(x => x.Id == id);
            var tracked = new EfRepository<Customer>(context).Table.Single(x => x.Id == id);
            ReloadContext();

            foreach (var customer in new[] { untracked, tracked })
            {
                var reference = Assert.Throws<InvalidOperationException>(() => _ = customer.BillingAddress);
                Assert.That(reference.Message, Does.Contain("LazyLoadOnDisposedContextWarning"));

                var collection = Assert.Throws<InvalidOperationException>(() => _ = customer.Addresses.Count);
                Assert.That(collection.Message, Does.Contain("LazyLoadOnDisposedContextWarning"));
            }
        }
    }
}
