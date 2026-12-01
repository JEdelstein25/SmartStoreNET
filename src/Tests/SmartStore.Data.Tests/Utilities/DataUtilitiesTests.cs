using System;
using System.IO;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Media;
using SmartStore.Data.Utilities;

namespace SmartStore.Data.Tests.Utilities
{
    /// <summary>
    /// DataMigrator.FixProductMainPictureIds and SqlBlobStream on the provider SMARTSTORE_TEST_DB selects.
    /// </summary>
    [TestFixture]
    public class DataUtilitiesTests
    {
        private UtilitiesTestDatabase _db;

        [OneTimeSetUp]
        public void CreateDatabase()
        {
            _db = UtilitiesTestDatabase.Create();
        }

        [OneTimeTearDown]
        public void DropDatabase()
        {
            _db?.Dispose();
        }

        private static MediaFile NewFile(string name) => new MediaFile
        {
            Name = name,
            MimeType = "image/png",
            MediaType = "image",
            Extension = "png",
            CreatedOnUtc = DateTime.UtcNow,
            UpdatedOnUtc = DateTime.UtcNow
        };

        private static Product NewProduct(string name, DateTime updatedOnUtc) => new Product
        {
            Name = name,
            CreatedOnUtc = updatedOnUtc,
            UpdatedOnUtc = updatedOnUtc
        };

        [Test]
        public void FixProductMainPictureIds_sets_first_picture_by_display_order_then_id()
        {
            var recent = DateTime.UtcNow.AddDays(-1);
            var old = DateTime.UtcNow.AddYears(-1);
            int wrongOrderId, noPicturesId, correctId, tieId, oldId;
            int lowOrderFile, firstTieFile, staleFile;

            using (var ctx = _db.CreateContext())
            {
                var files = Enumerable.Range(1, 6).Select(i => NewFile($"f{i}.png")).ToArray();
                ctx.Set<MediaFile>().AddRange(files);
                ctx.SaveChanges();

                // Main picture is the file with the higher display order: must become the lower one.
                var wrongOrder = NewProduct("wrong order", recent);
                // Has a main picture but no pictures any more: must become null.
                var noPictures = NewProduct("no pictures", recent);
                // Already correct: must not be counted.
                var correct = NewProduct("correct", recent);
                // Same display order: the lower ProductMediaFile id wins, even though its file id is higher.
                var tie = NewProduct("tie", recent);
                // Wrong, but outside ifModifiedSinceUtc in the second call.
                var stale = NewProduct("stale", old);
                ctx.Set<Product>().AddRange(wrongOrder, noPictures, correct, tie, stale);
                ctx.SaveChanges();

                void Link(Product p, MediaFile f, int order)
                {
                    ctx.Set<ProductMediaFile>().Add(new ProductMediaFile { ProductId = p.Id, MediaFileId = f.Id, DisplayOrder = order });
                    ctx.SaveChanges();
                }

                Link(wrongOrder, files[0], 2);
                Link(wrongOrder, files[1], 1);
                Link(correct, files[2], 1);
                Link(tie, files[4], 1);
                Link(tie, files[3], 1);
                Link(stale, files[5], 1);

                wrongOrder.MainPictureId = files[0].Id;
                noPictures.MainPictureId = files[0].Id;
                correct.MainPictureId = files[2].Id;
                tie.MainPictureId = null;
                stale.MainPictureId = null;
                ctx.SaveChanges();

                (wrongOrderId, noPicturesId, correctId, tieId, oldId) = (wrongOrder.Id, noPictures.Id, correct.Id, tie.Id, stale.Id);
                (lowOrderFile, firstTieFile, staleFile) = (files[1].Id, files[4].Id, files[5].Id);
            }

            using (var ctx = _db.CreateContext())
            {
                Assert.That(DataMigrator.FixProductMainPictureIds(ctx, DateTime.UtcNow.AddDays(-7)), Is.EqualTo(3));
            }

            using (var ctx = _db.CreateContext())
            {
                var main = ctx.Set<Product>().AsNoTracking().ToDictionary(x => x.Id, x => x.MainPictureId);
                Assert.That(main[wrongOrderId], Is.EqualTo(lowOrderFile));
                Assert.That(main[noPicturesId], Is.Null);
                Assert.That(main[tieId], Is.EqualTo(firstTieFile));
                Assert.That(main[oldId], Is.Null, "Older than ifModifiedSinceUtc");

                // Without a date every product is processed; only the stale one is still wrong.
                Assert.That(DataMigrator.FixProductMainPictureIds(ctx), Is.EqualTo(1));
                Assert.That(ctx.Set<Product>().AsNoTracking().Single(x => x.Id == oldId).MainPictureId, Is.EqualTo(staleFile));
            }
        }

        private int InsertBlob(byte[] data)
        {
            using var ctx = _db.CreateContext();
            var storage = new MediaStorage { Data = data };
            ctx.Set<MediaStorage>().Add(storage);
            ctx.SaveChanges();
            return storage.Id;
        }

        private SqlBlobStream OpenBlob(int id)
            => new SqlBlobStream(_db.DataProvider, _db.ConnectionString, "MediaStorage", "Data", "Id", id);

        [Test]
        public void SqlBlobStream_reads_blob_in_chunks()
        {
            // Not a multiple of the chunk size, and no repeating pattern that would hide a wrong offset.
            var data = new byte[100_003];
            new Random(117).NextBytes(data);
            var id = InsertBlob(data);
            // A second row, so that a query ignoring the key could return the wrong blob.
            InsertBlob(new byte[] { 1, 2, 3 });

            using var stream = OpenBlob(id);
            Assert.That(stream.Length, Is.EqualTo(data.Length));

            // Read into the middle of a larger buffer to check that the buffer offset is honored.
            var result = new MemoryStream();
            var buffer = new byte[4096 + 10];
            int read;
            while ((read = stream.Read(buffer, 10, 4096)) > 0)
            {
                result.Write(buffer, 10, read);
            }

            Assert.That(result.ToArray(), Is.EqualTo(data));
            Assert.That(stream.Position, Is.EqualTo(data.Length));
        }

        [Test]
        public void SqlBlobStream_seeks_forward_and_back()
        {
            var data = new byte[20_000];
            new Random(42).NextBytes(data);
            var id = InsertBlob(data);

            using var stream = OpenBlob(id);
            var chunk = new byte[100];

            stream.Seek(15_000, SeekOrigin.Begin);
            Assert.That(stream.Read(chunk, 0, chunk.Length), Is.EqualTo(100));
            Assert.That(chunk, Is.EqualTo(data.Skip(15_000).Take(100).ToArray()));

            // Backwards reopens the reader.
            stream.Position = 500;
            Assert.That(stream.Read(chunk, 0, chunk.Length), Is.EqualTo(100));
            Assert.That(chunk, Is.EqualTo(data.Skip(500).Take(100).ToArray()));
        }

        [Test]
        public void SqlBlobStream_throws_for_missing_row()
        {
            using var stream = OpenBlob(int.MaxValue);
            Assert.Throws<System.Data.DataException>(() => _ = stream.Length);
        }
    }
}
