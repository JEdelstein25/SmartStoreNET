using System;
using System.Linq;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Caching;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Data;
using SmartStore.Data.Tests;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Media.Imaging;
using SmartStore.Services.Media.Storage;

namespace SmartStore.Services.Tests.Media
{
    /// <summary>
    /// GetCachedFileById, which renders file URLs by id (e.g. each brand on the home page), on the database SMARTSTORE_TEST_DB selects.
    /// </summary>
    [TestFixture]
    public class MediaServiceFileCacheTests
    {
        private TestDatabase _db;
        private MemoryCacheManager _cache;

        [OneTimeSetUp]
        public void CreateDatabase()
        {
            _db = TestDatabase.Create();
        }

        [OneTimeTearDown]
        public void DropDatabase()
        {
            _db?.Dispose();
        }

        [SetUp]
        public void CreateCache()
        {
            var scopeAccessor = new CacheScopeAccessor();
            _cache = new MemoryCacheManager(new Work<ICacheScopeAccessor>(_ => scopeAccessor));
        }

        [TearDown]
        public void DisposeCache()
        {
            _cache?.Dispose();
        }

        private SmartObjectContext CreateContext(bool withCacheHook)
        {
            var ctx = _db.CreateContext();
            if (withCacheHook)
            {
                ctx.DbHookHandler = new DefaultDbHookHandler(new[]
                {
                    new Lazy<IDbSaveHook, HookMetadata>(() => new MediaFileCacheHook(_cache), HookMetadata.Create<MediaFileCacheHook, SmartObjectContext>(typeof(MediaFile), true))
                });
            }

            return ctx;
        }

        private MediaService CreateService(SmartObjectContext ctx)
        {
            var urlGenerator = new Mock<IMediaUrlGenerator>();
            urlGenerator
                .Setup(x => x.GenerateUrl(It.IsAny<MediaFileInfo>(), It.IsAny<ProcessImageQuery>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((MediaFileInfo file, ProcessImageQuery _, string _, bool _) => file == null ? "/media/0/default.png" : $"/media/{file.Id}/{file.Path}");

            return new MediaService(
                new EfRepository<MediaFile>(ctx),
                Mock.Of<IFolderService>(),
                Mock.Of<IMediaSearcher>(),
                Mock.Of<IMediaTypeResolver>(),
                urlGenerator.Object,
                Mock.Of<IEventPublisher>(),
                Mock.Of<ILanguageService>(),
                Mock.Of<ILocalizedEntityService>(),
                new MediaSettings(),
                Mock.Of<IImageProcessor>(),
                Mock.Of<IImageCache>(),
                null,
                () => Mock.Of<IMediaStorageProvider>(),
                null,
                _cache);
        }

        private static MediaFile NewFile(string name) => new MediaFile
        {
            Name = name,
            Extension = "png",
            MimeType = "image/png",
            MediaType = "image",
            Width = 120,
            Height = 80,
            CreatedOnUtc = DateTime.UtcNow,
            UpdatedOnUtc = DateTime.UtcNow
        };

        [Test]
        public void Serves_file_urls_from_the_cache_until_the_file_is_saved_or_deleted()
        {
            int brandId, otherId;
            using (var ctx = CreateContext(false))
            {
                // A file before ours, so that a lookup ignoring the id fails.
                var other = NewFile("other.png");
                var brand = NewFile("brand.png");
                ctx.Set<MediaFile>().AddRange(other, brand);
                ctx.SaveChanges();
                brandId = brand.Id;
                otherId = other.Id;
            }

            using (var ctx = CreateContext(false))
            {
                var service = CreateService(ctx);
                Assert.That(service.GetUrl(brandId, 256), Is.EqualTo($"/media/{brandId}/brand.png"));
                Assert.That(service.GetUrl(otherId, 256), Is.EqualTo($"/media/{otherId}/other.png"));
                Assert.That(service.GetUrl(0, 256), Is.EqualTo("/media/0/default.png"));

                var file = service.GetCachedFileById(brandId);
                Assert.That(file.Dimensions.Width, Is.EqualTo(120));
                Assert.That(file.MimeType, Is.EqualTo("image/png"));
            }

            // Changed behind the service's back (no hook): the cache still answers, without a query.
            using (var ctx = CreateContext(false))
            {
                ctx.Set<MediaFile>().Single(x => x.Id == brandId).Name = "renamed-without-hook.png";
                ctx.SaveChanges();
            }

            using (var ctx = CreateContext(false))
            {
                Assert.That(CreateService(ctx).GetUrl(brandId, 256), Is.EqualTo($"/media/{brandId}/brand.png"));
            }

            // Renamed through the shop, which runs the hook: the next URL has the new name.
            using (var ctx = CreateContext(true))
            {
                ctx.Set<MediaFile>().Single(x => x.Id == brandId).Name = "brand-2.png";
                ctx.SaveChanges();
            }

            using (var ctx = CreateContext(false))
            {
                var service = CreateService(ctx);
                Assert.That(service.GetUrl(brandId, 256), Is.EqualTo($"/media/{brandId}/brand-2.png"));
                Assert.That(service.GetUrl(otherId, 256), Is.EqualTo($"/media/{otherId}/other.png"), "other files stay cached");
            }

            // Deleted: falls back to the default image.
            using (var ctx = CreateContext(true))
            {
                ctx.Set<MediaFile>().Remove(ctx.Set<MediaFile>().Single(x => x.Id == brandId));
                ctx.SaveChanges();
            }

            using (var ctx = CreateContext(false))
            {
                var service = CreateService(ctx);
                Assert.That(service.GetCachedFileById(brandId), Is.Null);
                Assert.That(service.GetUrl(brandId, 256), Is.EqualTo("/media/0/default.png"));
            }
        }
    }
}
