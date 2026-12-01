using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Orders;
using SmartStore.Data.Setup;

namespace SmartStore.Data.Tests.Legacy
{
    /// <summary>
    /// Opens a copy of the legacy reference shop (#185) and loads its catalog, customers and orders. Needs the reference backup
    /// restored on the test server: <c>.agents/restore-reference-db &lt;dir&gt;/SmartStore.bak &lt;name&gt;</c>, then set
    /// SMARTSTORE_TEST_LEGACY_DB=&lt;name&gt; (see Fixtures/README.md for where to get the backup). Restore a copy: the test writes nothing
    /// but would not notice another process changing the database.
    /// </summary>
    [TestFixture]
    public class LegacyReferenceDatabaseTests
    {
        public const string DatabaseVariable = "SMARTSTORE_TEST_LEGACY_DB";

        [Test]
        public void Opens_the_reference_shop_and_loads_products_customers_and_orders_without_schema_changes()
        {
            var name = Environment.GetEnvironmentVariable(DatabaseVariable);
            if (string.IsNullOrWhiteSpace(name))
            {
                Assert.Ignore($"The legacy reference backup (SmartStore.bak from the legacy-reference workflow) is not restored: " +
                    $"restore a copy with .agents/restore-reference-db and set {DatabaseVariable} to its name.");
            }

            using var db = LegacyDatabase.OpenExisting(name.Trim());
            var before = db.SchemaSnapshot();

            using (var ctx = db.CreateContext())
            {
                LegacySchemaCheck.EnsureAtHead(ctx.Database.GetDbConnection(), LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId);

                var products = new EfRepository<Product>(ctx);
                var customers = new EfRepository<Customer>(ctx);
                var orders = new EfRepository<Order>(ctx);

                // Counts of the reference shop's generated data, independent of the model: they come from the backup itself.
                Assert.That(products.Table.Count(), Is.EqualTo(68));
                Assert.That(customers.Table.Count(), Is.EqualTo(66));
                Assert.That(orders.Table.Count(), Is.EqualTo(60));

                // Load every row with its main relations, so each mapped column and navigation is read once.
                var allProducts = products.Expand(products.TableUntracked, x => x.ProductCategories).ToList();
                Assert.That(allProducts.Select(x => x.Name), Has.All.Not.Empty);

                var allCustomers = customers.TableUntracked
                    .Include(x => x.CustomerRoleMappings).ThenInclude(x => x.CustomerRole)
                    .Include(x => x.Addresses)
                    .ToList();
                Assert.That(allCustomers.Count(x => x.IsSystemAccount), Is.EqualTo(3));
                Assert.That(allCustomers.Where(x => !x.IsSystemAccount).SelectMany(x => x.CustomerRoleMappings), Is.Not.Empty);

                var allOrders = orders.TableUntracked
                    .Include(x => x.OrderItems).ThenInclude(x => x.Product)
                    .Include(x => x.Customer)
                    .Include(x => x.BillingAddress)
                    .ToList();
                Assert.That(allOrders.SelectMany(x => x.OrderItems).Count(), Is.EqualTo(140));
                Assert.That(allOrders.SelectMany(x => x.OrderItems), Has.All.Matches<OrderItem>(x => x.Product != null));
                Assert.That(allOrders, Has.All.Matches<Order>(x => x.Customer != null && x.BillingAddress != null));
                Assert.That(allOrders.Sum(x => x.OrderTotal), Is.GreaterThan(0m));

                // Lazy loading through proxies on a tracked entity.
                var order = orders.Table.OrderBy(x => x.Id).First();
                Assert.That(order.OrderItems, Is.Not.Empty);
            }

            Assert.That(db.SchemaSnapshot(), Is.EqualTo(before));
        }
    }
}
