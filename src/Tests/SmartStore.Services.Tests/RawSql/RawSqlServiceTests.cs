using System;
using System.Linq;
using NUnit.Framework;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Logging;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Logging;
using SmartStore.Data;
using SmartStore.Data.Tests;
using SmartStore.Services.Catalog;
using SmartStore.Services.Customers;
using SmartStore.Services.Logging;

namespace SmartStore.Services.Tests.RawSql
{
    /// <summary>
    /// Services whose SQL Server only SQL task #91 replaced, on the database SMARTSTORE_TEST_DB selects (sqlserver | postgres).
    /// </summary>
    [SetUpFixture]
    public class GlobalSetup
    {
        [OneTimeSetUp]
        public void SetUp()
        {
            // Skipped tests list no reason at dotnet test's default verbosity; CI looks for this line.
            if (string.IsNullOrEmpty(TestDatabase.ProviderName))
            {
                TestContext.Error.WriteLine("Skipping the database tests: " + TestDatabase.SkipReason);
            }
        }
    }

    /// <summary>
    /// Each test gets its own database: the services delete across whole tables.
    /// </summary>
    public abstract class ServiceDatabaseTest
    {
        protected TestDatabase Db;

        [SetUp]
        public void CreateDatabase()
        {
            Db = TestDatabase.Create();

            // The services branch on the configured provider.
            DataSettings.Current.DataProvider = Db.DataProvider is PostgreSqlDataProvider ? "postgresql" : "sqlserver";
            DataSettings.Current.DataConnectionString = Db.ConnectionString;
        }

        [TearDown]
        public void DropDatabase()
        {
            DataSettings.Current.Reset();
            Db?.Dispose();
        }

        protected static readonly DateTime Now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    }

    public class DbLogServiceTests : ServiceDatabaseTest
    {
        private void AddLog(SmartObjectContext ctx, LogLevel level, DateTime createdOnUtc, string message)
        {
            ctx.Set<Log>().Add(new Log { LogLevel = level, CreatedOnUtc = createdOnUtc, ShortMessage = message, Logger = "test" });
        }

        private string[] RemainingMessages()
        {
            using var ctx = Db.CreateContext();
            return ctx.Set<Log>().Select(x => x.ShortMessage).OrderBy(x => x).ToArray();
        }

        [Test]
        public void ClearLog_by_date_and_level_deletes_only_older_entries_below_the_level()
        {
            using (var ctx = Db.CreateContext())
            {
                AddLog(ctx, LogLevel.Debug, Now.AddDays(-10), "old-debug");
                AddLog(ctx, LogLevel.Information, Now.AddDays(-10), "old-info");
                AddLog(ctx, LogLevel.Error, Now.AddDays(-10), "old-error");
                AddLog(ctx, LogLevel.Debug, Now.AddDays(-1), "new-debug");
                // Exactly at the cutoff: CreatedOnUtc <= toUtc, so it goes.
                AddLog(ctx, LogLevel.Warning, Now.AddDays(-5), "edge-warning");
                ctx.SaveChanges();
            }

            using (var ctx = Db.CreateContext())
            {
                new DbLogService(new EfRepository<Log>(ctx), null).ClearLog(Now.AddDays(-5), LogLevel.Error);
            }

            Assert.That(RemainingMessages(), Is.EqualTo(new[] { "new-debug", "old-error" }));
        }

        [Test]
        public void ClearLog_by_date_deletes_more_than_one_batch()
        {
            using (var ctx = Db.CreateContext())
            {
                // The service deletes 1000 rows per statement.
                for (var i = 0; i < 2500; i++)
                {
                    AddLog(ctx, LogLevel.Debug, Now.AddDays(-10), "old");
                }
                AddLog(ctx, LogLevel.Debug, Now, "new");
                ctx.SaveChanges();
            }

            using (var ctx = Db.CreateContext())
            {
                new DbLogService(new EfRepository<Log>(ctx), null).ClearLog(Now.AddDays(-1), LogLevel.Fatal);
            }

            Assert.That(RemainingMessages(), Is.EqualTo(new[] { "new" }));
        }

        [Test]
        public void ClearLog_deletes_everything()
        {
            using (var ctx = Db.CreateContext())
            {
                AddLog(ctx, LogLevel.Debug, Now, "a");
                AddLog(ctx, LogLevel.Fatal, Now, "b");
                ctx.SaveChanges();
            }

            using (var ctx = Db.CreateContext())
            {
                new DbLogService(new EfRepository<Log>(ctx), null).ClearLog();
            }

            Assert.That(RemainingMessages(), Is.Empty);

            // The table still takes new entries afterwards.
            using (var ctx = Db.CreateContext())
            {
                AddLog(ctx, LogLevel.Debug, Now, "after");
                ctx.SaveChanges();
            }
            Assert.That(RemainingMessages(), Is.EqualTo(new[] { "after" }));
        }
    }

    public class DeleteGuestCustomersTests : ServiceDatabaseTest
    {
        private static Customer Guest(string comment, DateTime createdOnUtc) => new Customer
        {
            CustomerGuid = Guid.NewGuid(),
            AdminComment = comment,
            Active = true,
            CreatedOnUtc = createdOnUtc,
            LastActivityDateUtc = createdOnUtc
        };

        private static void AddAttribute(SmartObjectContext ctx, Customer customer, string key)
        {
            ctx.Set<GenericAttribute>().Add(new GenericAttribute { EntityId = customer.Id, KeyGroup = "Customer", Key = key, Value = "v" });
        }

        private int Seed()
        {
            using var ctx = Db.CreateContext();

            var inRange = Guest("guest-in-range", Now.AddDays(-10));
            var inRangeWithCart = Guest("guest-in-range-cart", Now.AddDays(-10));
            var tooOld = Guest("guest-too-old", Now.AddDays(-100));
            var tooNew = Guest("guest-too-new", Now.AddDays(-1));
            var registered = Guest("registered", Now.AddDays(-10));
            registered.Email = "someone@example.com";
            registered.Username = "someone@example.com";
            var system = Guest("system", Now.AddDays(-10));
            system.IsSystemAccount = true;
            var withOrder = Guest("guest-with-order", Now.AddDays(-10));

            ctx.Set<Customer>().AddRange(inRange, inRangeWithCart, tooOld, tooNew, registered, system, withOrder);
            ctx.SaveChanges();

            ctx.Set<Order>().Add(new Order
            {
                OrderGuid = Guid.NewGuid(),
                Customer = withOrder,
                BillingAddress = new Address
                {
                    Country = new Country { Name = "United States", TwoLetterIsoCode = "US", ThreeLetterIsoCode = "USA" },
                    CreatedOnUtc = Now
                },
                CreatedOnUtc = Now,
                UpdatedOnUtc = Now
            });

            ctx.Set<ShoppingCartItem>().Add(new ShoppingCartItem
            {
                ShoppingCartType = ShoppingCartType.ShoppingCart,
                Quantity = 1,
                CreatedOnUtc = Now,
                UpdatedOnUtc = Now,
                Customer = inRangeWithCart,
                Product = new Product { Name = "Product", CreatedOnUtc = Now, UpdatedOnUtc = Now }
            });

            foreach (var c in new[] { inRange, inRangeWithCart, tooOld, tooNew, registered, withOrder })
            {
                AddAttribute(ctx, c, "a1");
                AddAttribute(ctx, c, "a2");
            }

            // An attribute of another key group with the same entity id stays.
            ctx.Set<GenericAttribute>().Add(new GenericAttribute { EntityId = inRange.Id, KeyGroup = "Product", Key = "p", Value = "v" });
            ctx.SaveChanges();

            return inRange.Id;
        }

        private string[] RemainingCustomers()
        {
            using var ctx = Db.CreateContext();
            return ctx.Set<Customer>().Select(x => x.AdminComment).OrderBy(x => x).ToArray();
        }

        private int AttributeCount(string keyGroup)
        {
            using var ctx = Db.CreateContext();
            return ctx.Set<GenericAttribute>().Count(x => x.KeyGroup == keyGroup);
        }

        private int Delete(DateTime? from, DateTime? to, bool onlyWithoutShoppingCart)
        {
            using var ctx = Db.CreateContext();
            return new CustomerService(new EfRepository<Customer>(ctx), null, null, null, null, null, null, null, null, null, null, null, null).DeleteGuestCustomers(from, to, onlyWithoutShoppingCart);
        }

        [Test]
        public void Deletes_guests_registered_in_the_date_range_with_their_attributes()
        {
            Seed();

            var deleted = Delete(Now.AddDays(-30), Now.AddDays(-5), onlyWithoutShoppingCart: false);

            Assert.That(deleted, Is.EqualTo(2));
            Assert.That(RemainingCustomers(), Is.EqualTo(new[] { "guest-too-new", "guest-too-old", "guest-with-order", "registered", "system" }));
            Assert.That(AttributeCount("Customer"), Is.EqualTo(8), "attributes of the 4 remaining customers that had any");
            Assert.That(AttributeCount("Product"), Is.EqualTo(1));

            using var ctx = Db.CreateContext();
            Assert.That(ctx.Set<ShoppingCartItem>().Count(), Is.Zero, "the deleted guest's cart item cascades");
        }

        [Test]
        public void Keeps_guests_with_a_shopping_cart_when_asked()
        {
            Seed();

            var deleted = Delete(Now.AddDays(-30), Now.AddDays(-5), onlyWithoutShoppingCart: true);

            Assert.That(deleted, Is.EqualTo(1));
            Assert.That(RemainingCustomers(), Does.Contain("guest-in-range-cart").And.Not.Contain("guest-in-range"));
            Assert.That(AttributeCount("Customer"), Is.EqualTo(10));
        }

        [Test]
        public void Without_dates_deletes_every_guest_without_activity()
        {
            Seed();

            var deleted = Delete(null, null, onlyWithoutShoppingCart: false);

            Assert.That(deleted, Is.EqualTo(4));
            Assert.That(RemainingCustomers(), Is.EqualTo(new[] { "guest-with-order", "registered", "system" }));
        }
    }

    public class ProductTagCountTests : ServiceDatabaseTest
    {
        private int _tagA, _tagB, _hiddenTag, _emptyTag;

        [SetUp]
        public void Seed()
        {
            using var ctx = Db.CreateContext();

            var tagA = new ProductTag { Name = "a", Published = true };
            var tagB = new ProductTag { Name = "b", Published = true };
            var hiddenTag = new ProductTag { Name = "hidden", Published = false };
            var emptyTag = new ProductTag { Name = "empty", Published = true };

            Product P(string name, params ProductTag[] tags)
            {
                var p = new Product { Name = name, Published = true, Visibility = ProductVisibility.Full, CreatedOnUtc = Now, UpdatedOnUtc = Now };
                foreach (var t in tags) p.ProductTags.Add(t);
                ctx.Set<Product>().Add(p);
                return p;
            }

            P("visible", tagA, tagB, hiddenTag);
            P("visible2", tagA);
            var unpublished = P("unpublished", tagA, emptyTag);
            unpublished.Published = false;
            var deleted = P("deleted", tagA, emptyTag);
            deleted.Deleted = true;
            var searchOnly = P("search-only", tagA, emptyTag);
            searchOnly.Visibility = ProductVisibility.SearchResults;
            var store1 = P("store1-only", tagB);
            store1.LimitedToStores = true;
            var store2 = P("store2-only", tagB, hiddenTag);
            store2.LimitedToStores = true;
            ctx.SaveChanges();

            ctx.Set<StoreMapping>().AddRange(
                new StoreMapping { EntityName = "Product", EntityId = store1.Id, StoreId = 1 },
                new StoreMapping { EntityName = "Product", EntityId = store2.Id, StoreId = 2 },
                // Same id, other entity: does not make store2-only visible in store 1.
                new StoreMapping { EntityName = "Category", EntityId = store2.Id, StoreId = 1 });
            ctx.SaveChanges();

            (_tagA, _tagB, _hiddenTag, _emptyTag) = (tagA.Id, tagB.Id, hiddenTag.Id, emptyTag.Id);
        }

        private int Count(int tagId, int storeId, bool includeHidden)
        {
            using var ctx = Db.CreateContext();
            var service = new ProductTagService(new EfRepository<ProductTag>(ctx), new EfRepository<StoreMapping>(ctx), NullCache.Instance);
            return service.GetProductCount(tagId, storeId, includeHidden);
        }

        [Test]
        public void Counts_published_fully_visible_products_in_the_store()
        {
            Assert.That(Count(_tagA, 1, false), Is.EqualTo(2));
            Assert.That(Count(_tagB, 1, false), Is.EqualTo(2), "visible + store1-only");
            Assert.That(Count(_tagB, 2, false), Is.EqualTo(2), "visible + store2-only");
            Assert.That(Count(_tagB, 3, false), Is.EqualTo(1), "visible only");
            Assert.That(Count(_tagB, 0, false), Is.EqualTo(3), "store 0 ignores store mappings");
            Assert.That(Count(_emptyTag, 0, true), Is.Zero);
        }

        [Test]
        public void Unpublished_tags_count_only_with_includeHidden()
        {
            Assert.That(Count(_hiddenTag, 1, false), Is.Zero);
            Assert.That(Count(_hiddenTag, 1, true), Is.EqualTo(1));
            Assert.That(Count(_hiddenTag, 2, true), Is.EqualTo(2));
        }
    }
}
