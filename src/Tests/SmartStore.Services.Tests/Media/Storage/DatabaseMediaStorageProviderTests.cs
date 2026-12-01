using System;
using System.IO;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Media;
using SmartStore.Data;
using SmartStore.Data.Tests;
using SmartStore.Services.Media.Storage;

namespace SmartStore.Services.Tests.Media.Storage
{
    /// <summary>
    /// DatabaseMediaStorageProvider on the database SMARTSTORE_TEST_DB selects (sqlserver | postgres).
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

    [TestFixture]
    public class DatabaseMediaStorageProviderTests
    {
        private TestDatabase _db;
        private bool _isPostgres;

        [OneTimeSetUp]
        public void CreateDatabase()
        {
            _db = TestDatabase.Create();
            _isPostgres = _db.DataProvider is PostgreSqlDataProvider;

            // The provider's blob stream opens its own connection from the data settings.
            DataSettings.Current.DataProvider = _isPostgres ? "postgresql" : "sqlserver";
            DataSettings.Current.DataConnectionString = _db.ConnectionString;
        }

        [OneTimeTearDown]
        public void DropDatabase()
        {
            DataSettings.Current.Reset();
            _db?.Dispose();
        }

        private static byte[] RandomBytes(int length, int seed)
        {
            var data = new byte[length];
            new Random(seed).NextBytes(data);
            return data;
        }

        private static DatabaseMediaStorageProvider CreateProvider(SmartObjectContext ctx, IEfDataProvider dataProvider)
            => new DatabaseMediaStorageProvider(
                ctx,
                new EfRepository<MediaStorage>(ctx),
                new EfRepository<MediaFile>(ctx),
                new Lazy<IEfDataProvider>(() => dataProvider));

        private MediaFile InsertFile(SmartObjectContext ctx, int? mediaStorageId = null)
        {
            var file = new MediaFile
            {
                Name = "blob.bin",
                MimeType = "application/octet-stream",
                MediaType = "bin",
                Extension = "bin",
                MediaStorageId = mediaStorageId,
                CreatedOnUtc = DateTime.UtcNow,
                UpdatedOnUtc = DateTime.UtcNow
            };

            ctx.Set<MediaFile>().Add(file);
            ctx.SaveChanges();
            return file;
        }

        /// <summary>
        /// Reads the whole stream in chunks smaller than the blob, into the middle of a larger buffer.
        /// </summary>
        private static byte[] ReadInChunks(Stream stream)
        {
            const int offset = 13, chunk = 64 * 1024 - 1;
            var buffer = new byte[offset + chunk + 5];
            var result = new MemoryStream();
            int read;
            while ((read = stream.Read(buffer, offset, chunk)) > 0)
            {
                result.Write(buffer, offset, read);
            }

            return result.ToArray();
        }

        private void AssertReadsBack(int mediaFileId, byte[] expected)
        {
            using var ctx = _db.CreateContext();
            var provider = CreateProvider(ctx, _db.DataProvider);
            var file = ctx.Set<MediaFile>().Single(x => x.Id == mediaFileId);

            Assert.That(provider.GetSize(file), Is.EqualTo(expected.Length));

            using (var stream = provider.OpenRead(file))
            {
                Assert.That(stream.Length, Is.EqualTo(expected.Length));
                Assert.That(ReadInChunks(stream), Is.EqualTo(expected), "OpenRead in chunks");
            }

            Assert.That(provider.Load(file), Is.EqualTo(expected), "Load");
            Assert.That(provider.LoadAsync(file).GetAwaiter().GetResult(), Is.EqualTo(expected), "LoadAsync");
        }

        private int CountStorage(int id)
        {
            using var ctx = _db.CreateContext();
            return ctx.Set<MediaStorage>().Count(x => x.Id == id);
        }

        [Test]
        public void Saves_5MB_blob_and_reads_it_back_byte_identical()
        {
            // Not a multiple of the chunk size.
            var data = RandomBytes(5 * 1024 * 1024 + 7, 198);
            // A row before ours, so that an insert returning the wrong id or a read ignoring the key fails.
            int fileId, storageId, otherId;

            using (var ctx = _db.CreateContext())
            {
                var other = InsertFile(ctx);
                otherId = other.Id;
                CreateProvider(ctx, _db.DataProvider).Save(other, MediaStorageItem.FromStream(new MemoryStream(new byte[] { 1, 2, 3 })));

                var file = InsertFile(ctx);
                CreateProvider(ctx, _db.DataProvider).Save(file, MediaStorageItem.FromStream(new MemoryStream(data)));

                Assert.That(file.MediaStorageId, Is.Not.Null.And.Not.EqualTo(other.MediaStorageId));
                Assert.That(file.Size, Is.EqualTo(data.Length));
                (fileId, storageId) = (file.Id, file.MediaStorageId.Value);
            }

            AssertReadsBack(fileId, data);

            // Saving again updates the same row; the new blob is shorter, so leftover bytes would show.
            var update = RandomBytes(3 * 1024 * 1024 + 1, 199);
            using (var ctx = _db.CreateContext())
            {
                var file = ctx.Set<MediaFile>().Single(x => x.Id == fileId);
                CreateProvider(ctx, _db.DataProvider).SaveAsync(file, MediaStorageItem.FromStream(new MemoryStream(update))).GetAwaiter().GetResult();
                Assert.That(file.MediaStorageId, Is.EqualTo(storageId));
                Assert.That(file.Size, Is.EqualTo(update.Length));
            }

            AssertReadsBack(fileId, update);
            AssertReadsBack(otherId, new byte[] { 1, 2, 3 });
        }

        [Test]
        public void Reads_blob_written_by_the_old_version()
        {
            var data = RandomBytes(1024 * 1024 + 3, 42);
            int storageId;

            if (_isPostgres)
            {
                // The old version saved blobs on databases other than SQL Server as entities.
                using var ctx = _db.CreateContext();
                var storage = new MediaStorage { Data = data };
                ctx.Set<MediaStorage>().Add(storage);
                ctx.SaveChanges();
                storageId = storage.Id;
            }
            else
            {
                // The old SaveFast statement, with DbContextExtensions.InsertInto's identity query.
                using var connection = new SqlConnection(_db.ConnectionString);
                connection.Open();
                using var command = new SqlCommand("INSERT INTO [MediaStorage] (Data) Values(@p0); SELECT @@IDENTITY;", connection);
                command.Parameters.AddWithValue("@p0", data);
                storageId = (int)(decimal)command.ExecuteScalar();
            }

            int fileId;
            using (var ctx = _db.CreateContext())
            {
                fileId = InsertFile(ctx, storageId).Id;
            }

            AssertReadsBack(fileId, data);
        }

        [Test]
        public void Save_joins_the_context_transaction()
        {
            // MediaMover saves every blob in one transaction and rolls back on failure.
            using var ctx = _db.CreateContext();
            var file = InsertFile(ctx);
            var provider = CreateProvider(ctx, _db.DataProvider);

            using (var tx = ctx.BeginTransaction())
            {
                provider.Save(file, MediaStorageItem.FromStream(new MemoryStream(RandomBytes(10_000, 7))));
                tx.Rollback();
            }

            Assert.That(file.MediaStorageId, Is.Not.Null);
            Assert.That(CountStorage(file.MediaStorageId.Value), Is.Zero);
        }
    }
}
