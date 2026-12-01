using System;
using System.Linq;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Data.Tests;
using SmartStore.GoogleMerchantCenter.Data;
using SmartStore.GoogleMerchantCenter.Domain;
using SmartStore.GoogleMerchantCenter.Models;
using SmartStore.GoogleMerchantCenter.Services;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.GoogleMerchantCenter.Tests
{
    /// <summary>
    /// Saving the product edit page with the GMC tab: the admin publishes ModelBoundEvent with the tab's
    /// GoogleProductModel in CustomProperties["GMC"], and Events writes the GoogleProduct row.
    /// </summary>
    [TestFixture]
    public class ProductEditTabSaveTests
    {
        private TestDatabase _db;
        private int _productId;

        private class ProductEditModel : TabbableModel
        {
        }

        [OneTimeSetUp]
        public void CreateShop()
        {
            _db = TestDatabase.Create();

            using (var ctx = CreateContext())
            {
                PluginDatabase.Install(ctx);
            }

            using var core = _db.CreateContext();
            var product = new Product { Name = "Tab Shirt", CreatedOnUtc = DateTime.UtcNow, UpdatedOnUtc = DateTime.UtcNow };
            core.Set<Product>().Add(product);
            core.SaveChanges();
            _productId = product.Id;
        }

        [OneTimeTearDown]
        public void DropShop()
        {
            _db?.Dispose();
        }

        [Test]
        public void Tab_inserts_updates_and_removes_the_GoogleProduct_row()
        {
            Save(new GoogleProductModel { ProductId = _productId, Export2 = true, Gender = "unisex", Color = "navy", Multipack2 = 4, IsAdult = false, CustomLabel0 = "Winter" });

            var row = Row();
            Assert.That(row, Is.Not.Null);
            Assert.That((row.Gender, row.Color, row.Multipack, row.IsAdult, row.CustomLabel0, row.Export, row.IsTouched),
                Is.EqualTo(("unisex", "navy", 4, (bool?)false, "Winter", true, true)));

            // Not exported counts as edited, so the row stays with the other values cleared.
            Save(new GoogleProductModel { ProductId = _productId, Export2 = false });

            row = Row();
            Assert.That(row, Is.Not.Null);
            Assert.That((row.Gender, row.Color, row.Multipack, row.Export, row.IsTouched), Is.EqualTo(((string)null, (string)null, 0, false, true)));

            // Back to the defaults: nothing is edited, so the row goes.
            Save(new GoogleProductModel { ProductId = _productId, Export2 = true });

            Assert.That(Row(), Is.Null);
        }

        [Test]
        public void Models_without_a_GMC_tab_are_ignored()
        {
            Assert.DoesNotThrow(() => Save(null));
            Assert.That(Row(), Is.Null);
        }

        private void Save(GoogleProductModel tab)
        {
            var model = new ProductEditModel { Id = _productId };
            if (tab != null)
            {
                model.CustomProperties["GMC"] = tab;
            }

            using var ctx = CreateContext();
            new Events(new GoogleFeedService(new EfRepository<GoogleProductRecord>(ctx), ctx, null, null, null))
                .HandleEvent(new ModelBoundEvent(model, null, null));
        }

        private GoogleProductRecord Row()
        {
            using var ctx = CreateContext();
            return ctx.Set<GoogleProductRecord>().SingleOrDefault(x => x.ProductId == _productId);
        }

        private GoogleProductObjectContext CreateContext()
        {
            return new GoogleProductObjectContext(PluginObjectContext.CreateOptions<GoogleProductObjectContext>(_db.DataProvider, _db.ConnectionString));
        }
    }
}
