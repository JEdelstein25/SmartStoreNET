using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Web.Framework.Tests.Modelling
{
    [TestFixture]
    public class SmartMetadataProviderTests
    {
        private class IconModel
        {
            [UIHint("Media"), AdditionalMetadata("album", "content"), AdditionalMetadata("typeFilter", ".ico")]
            public int? FavIconMediaFileId { get; set; }

            [AdditionalMetadata("multiple", true)]
            public int[] SelectedStoreIds { get; set; }
        }

        [Test]
        public void AdditionalMetadata_values_are_in_AdditionalValues_by_name()
        {
            // Editor templates read these with WebViewPage.GetMetadata, e.g. the Media template's album and typeFilter.
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddControllersWithViews().AddSmartModelBinding();
            var provider = services.BuildServiceProvider().GetRequiredService<IModelMetadataProvider>();

            var icon = provider.GetMetadataForProperty(typeof(IconModel), nameof(IconModel.FavIconMediaFileId));
            var stores = provider.GetMetadataForProperty(typeof(IconModel), nameof(IconModel.SelectedStoreIds));

            Assert.Multiple(() =>
            {
                Assert.That(icon.TemplateHint, Is.EqualTo("Media"));
                Assert.That(icon.AdditionalValues["album"], Is.EqualTo("content"));
                Assert.That(icon.AdditionalValues["typeFilter"], Is.EqualTo(".ico"));
                Assert.That(stores.AdditionalValues["multiple"], Is.EqualTo(true));
            });
        }
    }
}
