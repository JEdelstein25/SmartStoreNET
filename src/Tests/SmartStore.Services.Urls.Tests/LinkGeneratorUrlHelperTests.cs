using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using SmartStore.Services.Seo;

namespace SmartStore.Services.Tests.Urls
{
    // The XML sitemap builds its node and index URLs through LinkGeneratorUrlHelper.
    [TestFixture]
    public class LinkGeneratorUrlHelperTests
    {
        private LinkGenerator _linkGenerator;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddRouting();
            services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(
                CreateEndpoint("Category", "{SeName}"),
                CreateEndpoint("XmlSitemap", "sitemap.xml"),
                CreateEndpoint("TopicSlug", "boards/topic/{id}/{slug?}")));

            _linkGenerator = services.BuildServiceProvider().GetRequiredService<LinkGenerator>();
        }

        private static Endpoint CreateEndpoint(string name, string pattern)
        {
            var builder = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0);
            builder.Metadata.Add(new RouteNameMetadata(name));
            return builder.Build();
        }

        [Test]
        public void Category_url()
        {
            var urlHelper = LinkGeneratorUrlHelper.WithoutRequest(_linkGenerator, PathString.Empty);

            Assert.That(urlHelper.RouteUrl("Category", new { SeName = "notebooks" }), Is.EqualTo("/notebooks"));
        }

        [Test]
        public void Category_url_starts_with_path_base()
        {
            var urlHelper = LinkGeneratorUrlHelper.WithoutRequest(_linkGenerator, new PathString("/shop"));

            Assert.That(urlHelper.RouteUrl("Category", new { SeName = "notebooks" }), Is.EqualTo("/shop/notebooks"));
        }

        [Test]
        public void Sitemap_index_url_puts_index_in_query()
        {
            var urlHelper = LinkGeneratorUrlHelper.WithoutRequest(_linkGenerator, PathString.Empty);

            Assert.That(urlHelper.RouteUrl("XmlSitemap", new { index = 2 }), Is.EqualTo("/sitemap.xml?index=2"));
        }

        [Test]
        public void Forum_topic_url()
        {
            var urlHelper = LinkGeneratorUrlHelper.WithoutRequest(_linkGenerator, PathString.Empty);

            Assert.That(urlHelper.RouteUrl("TopicSlug", new { id = 5, slug = "my-topic" }), Is.EqualTo("/boards/topic/5/my-topic"));
        }
    }
}
