using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Data.Tests;
using SmartStore.Data.Tests.Legacy;
using SmartStore.GoogleMerchantCenter.Data;
using SmartStore.GoogleMerchantCenter.Domain;
using SmartStore.GoogleMerchantCenter.Services;

namespace SmartStore.GoogleMerchantCenter.Tests
{
    /// <summary>
    /// The plugin's table and the admin grid query on the database SMARTSTORE_TEST_DB names (sqlserver or postgres).
    /// </summary>
    [TestFixture]
    public class GoogleFeedServiceTests
    {
        private TestDatabase _db;

        [OneTimeSetUp]
        public void CreateShop()
        {
            _db = TestDatabase.Create();

            using (var ctx = CreateContext(_db))
            {
                Assert.That(PluginDatabase.Install(ctx), Is.True);
            }

            Product P(string name, string sku, bool deleted = false, ProductVisibility visibility = ProductVisibility.Full) => new Product
            {
                Name = name,
                Sku = sku,
                ProductType = sku == "C" ? ProductType.BundledProduct : ProductType.SimpleProduct,
                Deleted = deleted,
                Visibility = visibility,
                CreatedOnUtc = new DateTime(2020, 1, 1),
                UpdatedOnUtc = new DateTime(2020, 1, 1)
            };

            var products = new[]
            {
                P("Elder Hat", "E"),
                P("banana shirt", "B"),
                P("Date Shirt", "D"),
                P("Apple Shirt", "A"),
                P("Cherry Hat", "C"),
                P("Fig Shirt", "F", deleted: true),
                P("Grape Shirt", "G", visibility: ProductVisibility.Hidden)
            };

            using (var core = _db.CreateContext())
            {
                core.Set<Product>().AddRange(products);
                core.SaveChanges();
            }

            int Id(string sku) => products.Single(x => x.Sku == sku).Id;
            GoogleProductRecord G(string sku, bool touched) => new GoogleProductRecord
            {
                ProductId = Id(sku),
                IsTouched = touched,
                CreatedOnUtc = DateTime.UtcNow,
                UpdatedOnUtc = DateTime.UtcNow
            };

            using (var ctx = CreateContext(_db))
            {
                var apple = G("A", true);
                apple.Taxonomy = "Apparel & Accessories > Clothing > Shirts & Tops";
                apple.Export = false;
                apple.Multipack = 2;
                apple.IsBundle = true;
                apple.CustomLabel4 = "Summer";

                var date = G("D", true);
                date.Gender = "male";

                ctx.Set<GoogleProductRecord>().AddRange(apple, date, G("C", false), G("F", true));
                ctx.SaveChanges();
            }
        }

        [OneTimeTearDown]
        public void DropShop()
        {
            _db?.Dispose();
        }

        [Test]
        public void Grid_pages_visible_products_ordered_by_name_without_case()
        {
            Assert.That(Names(0, 2), Is.EqualTo(new[] { "Apple Shirt", "banana shirt" }));
            Assert.That(Names(1, 2), Is.EqualTo(new[] { "Cherry Hat", "Date Shirt" }));
            Assert.That(Names(2, 2), Is.EqualTo(new[] { "Elder Hat" }));
            Assert.That(Names(3, 2), Is.Empty);

            var page = Grid(1, 2);
            Assert.That(page.TotalCount, Is.EqualTo(5));
            Assert.That(page.PageIndex, Is.EqualTo(1));
            Assert.That(page.PageSize, Is.EqualTo(2));
            Assert.That(page.HasNextPage, Is.True);
        }

        [Test]
        public void Grid_filters_by_name_part_without_case_and_by_touched()
        {
            Assert.That(Names(0, 10, "SHIRT"), Is.EqualTo(new[] { "Apple Shirt", "banana shirt", "Date Shirt" }));
            Assert.That(Grid(0, 10, "SHIRT").TotalCount, Is.EqualTo(3));

            Assert.That(Names(0, 10, touched: "touched"), Is.EqualTo(new[] { "Apple Shirt", "Date Shirt" }));
            // Products without a GoogleProduct row count as untouched.
            Assert.That(Names(0, 10, touched: "untouched"), Is.EqualTo(new[] { "banana shirt", "Cherry Hat", "Elder Hat" }));

            Assert.That(Names(0, 10, "hat", "untouched"), Is.EqualTo(new[] { "Cherry Hat", "Elder Hat" }));

            var page = Grid(1, 1, "shirt", "touched");
            Assert.That(page.Select(x => x.Name), Is.EqualTo(new[] { "Date Shirt" }));
            Assert.That(page.TotalCount, Is.EqualTo(2));

            Assert.That(Grid(0, 10, "no such product").TotalCount, Is.EqualTo(0));
        }

        [Test]
        public void Grid_rows_carry_the_Google_data_or_its_defaults()
        {
            var rows = Grid(0, 10).ToDictionary(x => x.SKU);

            var apple = rows["A"];
            Assert.That(apple.Id, Is.EqualTo(apple.ProductId));
            Assert.That(apple.Name, Is.EqualTo("Apple Shirt"));
            Assert.That(apple.Taxonomy, Is.EqualTo("Apparel & Accessories > Clothing > Shirts & Tops"));
            Assert.That(apple.Export, Is.EqualTo(0));
            Assert.That(apple.Multipack, Is.EqualTo(2));
            Assert.That(apple.IsBundle, Is.True);
            Assert.That(apple.IsAdult, Is.Null);
            Assert.That(apple.CustomLabel4, Is.EqualTo("Summer"));

            Assert.That(rows["D"].Gender, Is.EqualTo("male"));

            // No GoogleProduct row: exported, no multipack, nothing else set.
            var banana = rows["B"];
            Assert.That(banana.Export, Is.EqualTo(1));
            Assert.That(banana.Multipack, Is.EqualTo(0));
            Assert.That(banana.Taxonomy, Is.Null);
            Assert.That(banana.IsBundle, Is.Null);

            Assert.That(rows["C"].ProductType, Is.EqualTo(ProductType.BundledProduct));
            Assert.That(rows["C"].Export, Is.EqualTo(1));
        }

        [Test]
        public void Uninstall_drops_the_GoogleProduct_table_but_not_Product()
        {
            using var db = TestDatabase.Create();
            using (var core = db.CreateContext())
            {
                core.Set<Product>().Add(new Product { Name = "Kept", CreatedOnUtc = DateTime.UtcNow, UpdatedOnUtc = DateTime.UtcNow });
                core.SaveChanges();
            }

            using (var ctx = CreateContext(db))
            {
                Assert.That(PluginDatabase.Install(ctx), Is.True);
                Assert.That(PluginDatabase.Install(ctx), Is.False);
                PluginDatabase.Uninstall(ctx);
            }

            using (var core = db.CreateContext())
            {
                Assert.That(core.Set<Product>().Select(x => x.Name).ToList(), Is.EqualTo(new[] { "Kept" }));
            }

            using (var ctx = CreateContext(db))
            {
                Assert.That(() => ctx.Set<GoogleProductRecord>().Count(), Throws.Exception);
            }
        }

        [Test]
        public void A_4_2_shop_with_the_plugin_installed_is_used_as_it_is()
        {
            using var legacy = LegacyDatabase.CreateFromFixture();
            var before = legacy.SchemaSnapshot();

            using (var ctx = CreateContext(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                Assert.DoesNotThrow(() => PluginDatabase.EnsureAtHead(ctx));
                Assert.That(PluginDatabase.Install(ctx), Is.False);

                var page = new GoogleFeedService(new EfRepository<GoogleProductRecord>(ctx), ctx, null, null, null).GetGridProducts(0, 10);
                Assert.That(page.TotalCount, Is.EqualTo(0));
            }

            Assert.That(legacy.SchemaSnapshot(), Is.EqualTo(before));
        }

        private string[] Names(int pageIndex, int pageSize, string name = null, string touched = null)
        {
            return Grid(pageIndex, pageSize, name, touched).Select(x => x.Name).ToArray();
        }

        private Core.IPagedList<Models.GoogleProductModel> Grid(int pageIndex, int pageSize, string name = null, string touched = null)
        {
            using var ctx = CreateContext(_db);
            var service = new GoogleFeedService(new EfRepository<GoogleProductRecord>(ctx), ctx, null, null, null);
            var page = service.GetGridProducts(pageIndex, pageSize, name, touched);
            // Load the page before the context goes.
            _ = page.TotalCount;
            return page;
        }

        private static GoogleProductObjectContext CreateContext(TestDatabase db) => CreateContext(db.DataProvider, db.ConnectionString);

        private static GoogleProductObjectContext CreateContext(IEfDataProvider provider, string connectionString)
        {
            return new GoogleProductObjectContext(PluginObjectContext.CreateOptions<GoogleProductObjectContext>(provider, connectionString));
        }
    }
}
