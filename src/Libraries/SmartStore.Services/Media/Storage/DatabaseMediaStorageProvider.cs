using System;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Plugins;
using SmartStore.Data;
using SmartStore.Data.Utilities;

namespace SmartStore.Services.Media.Storage
{
    [SystemName("MediaStorage.SmartStoreDatabase")]
    [FriendlyName("Database")]
    [DisplayOrder(0)]
    public class DatabaseMediaStorageProvider : IMediaStorageProvider, ISupportsMediaMoving
    {
        class MediaStorageBlobStream : SqlBlobStream
        {
            public MediaStorageBlobStream(
                IEfDataProvider dataProvider,
                string connectionString,
                int mediaStorageId)
                : base(dataProvider, connectionString, "MediaStorage", "Data", "Id", mediaStorageId)
            {
            }
        }

        private readonly IDbContext _dbContext;
        private readonly IRepository<MediaStorage> _mediaStorageRepo;
        private readonly IRepository<MediaFile> _mediaFileRepo;
        private readonly Lazy<IEfDataProvider> _dataProvider;

        public DatabaseMediaStorageProvider(
            IDbContext dbContext,
            IRepository<MediaStorage> mediaStorageRepo,
            IRepository<MediaFile> mediaFileRepo,
            Lazy<IEfDataProvider> dataProvider)
        {
            _dbContext = dbContext;
            _mediaStorageRepo = mediaStorageRepo;
            _mediaFileRepo = mediaFileRepo;
            _dataProvider = dataProvider;
        }

        public static string SystemName => "MediaStorage.SmartStoreDatabase";

        private Stream CreateBlobStream(int mediaStorageId)
        {
            return new MediaStorageBlobStream(_dataProvider.Value, DataSettings.Current.DataConnectionString, mediaStorageId);
        }

        public bool IsCloudStorage { get; } = false;

        public string GetPublicUrl(MediaFile mediaFile)
        {
            return null;
        }

        public long GetSize(MediaFile mediaFile)
        {
            Guard.NotNull(mediaFile, nameof(mediaFile));

            var id = mediaFile.MediaStorageId ?? 0;
            if (id == 0)
            {
                return 0;
            }

            using (var stream = CreateBlobStream(id))
            {
                return stream.Length;
            }
        }

        public Stream OpenRead(MediaFile mediaFile)
        {
            Guard.NotNull(mediaFile, nameof(mediaFile));

            if (mediaFile.MediaStorageId > 0)
            {
                return CreateBlobStream(mediaFile.MediaStorageId.Value);
            }

            return null;
        }

        public byte[] Load(MediaFile mediaFile)
        {
            Guard.NotNull(mediaFile, nameof(mediaFile));

            if (mediaFile.MediaStorageId == null)
            {
                return new byte[0];
            }

            using (var stream = CreateBlobStream(mediaFile.MediaStorageId.Value))
            {
                return stream.ToByteArray();
            }
        }

        public async Task<byte[]> LoadAsync(MediaFile mediaFile)
        {
            Guard.NotNull(mediaFile, nameof(mediaFile));

            if (mediaFile.MediaStorageId == null)
            {
                return new byte[0];
            }

            using (var stream = CreateBlobStream(mediaFile.MediaStorageId.Value))
            {
                return await stream.ToByteArrayAsync();
            }
        }

        public void Save(MediaFile mediaFile, MediaStorageItem item)
        {
            Guard.NotNull(mediaFile, nameof(mediaFile));

            if (item == null)
            {
                mediaFile.ApplyBlob(null);
            }
            else
            {
                SaveInternal(mediaFile, item);
            }

            _mediaFileRepo.Update(mediaFile);
        }

        private void SaveInternal(MediaFile mediaFile, MediaStorageItem item)
        {
            using (item)
            {
                SaveFast(mediaFile, item);
            }

            _mediaFileRepo.Update(mediaFile);
        }

        public Task SaveAsync(MediaFile mediaFile, MediaStorageItem item)
        {
            // SaveFast streams the source synchronously, as before for SQL Server.
            Save(mediaFile, item);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Streams the blob into MediaStorage.Data (varbinary(max) on SQL Server, bytea on PostgreSQL) without
        /// buffering it, on the context's connection and inside its current transaction.
        /// </summary>
        private int SaveFast(MediaFile mediaFile, MediaStorageItem item)
        {
            var db = ((DbContext)_dbContext).Database;
            var data = CreateDataParameter(mediaFile, item);

            if (mediaFile.MediaStorageId == null)
            {
                // Insert new blob
                mediaFile.MediaStorageId = db.SqlQueryRaw<int>(GetInsertSql(db), data).AsEnumerable().First();
            }
            else
            {
                // Update existing blob
                db.ExecuteSqlRaw(UpdateSql, data, CreateIdParameter(mediaFile.MediaStorageId.Value));
            }

            return mediaFile.MediaStorageId.Value;
        }

        // Double-quoted identifiers work on both providers (SQL Server with QUOTED_IDENTIFIER ON, which SqlClient sets).
        // The scalar column must be named "Value" for SqlQueryRaw<int>.
        private static string GetInsertSql(DatabaseFacade db) => db.IsNpgsql()
            ? "INSERT INTO \"MediaStorage\" (\"Data\") VALUES (@data) RETURNING \"Id\" AS \"Value\""
            : "INSERT INTO \"MediaStorage\" (\"Data\") VALUES (@data); SELECT CAST(SCOPE_IDENTITY() AS int) AS \"Value\"";

        private const string UpdateSql = "UPDATE \"MediaStorage\" SET \"Data\" = @data WHERE \"Id\" = @id";

        private DbParameter CreateDataParameter(MediaFile mediaFile, MediaStorageItem item)
        {
            var sourceStream = item.SourceStream;
            mediaFile.Size = (int)sourceStream.Length;

            // A Stream value is sent in chunks by both SqlClient and Npgsql. Size -1 makes it varbinary(max) on SQL Server.
            var p = _dataProvider.Value.GetParameter();
            p.ParameterName = "data";
            p.DbType = DbType.Binary;
            p.Size = -1;
            p.Value = sourceStream;
            return p;
        }

        private DbParameter CreateIdParameter(int id)
        {
            var p = _dataProvider.Value.GetParameter();
            p.ParameterName = "id";
            p.DbType = DbType.Int32;
            p.Value = id;
            return p;
        }

        public void Remove(params MediaFile[] mediaFiles)
        {
            using (var scope = new DbContextScope(ctx: _mediaFileRepo.Context, autoCommit: false))
            {
                foreach (var media in mediaFiles)
                {
                    media.ApplyBlob(null);
                }

                scope.Commit();
            }
        }

        public void ChangeExtension(MediaFile mediaFile, string extension)
        {
            // Do nothing
        }

        public void MoveTo(ISupportsMediaMoving target, MediaMoverContext context, MediaFile mediaFile)
        {
            Guard.NotNull(target, nameof(target));
            Guard.NotNull(context, nameof(context));
            Guard.NotNull(mediaFile, nameof(mediaFile));

            if (mediaFile.MediaStorageId != null)
            {
                // Let target store data (into a file for example)
                target.Receive(context, mediaFile, OpenRead(mediaFile));

                // Remove picture binary from DB
                try
                {
                    _mediaStorageRepo.Delete(mediaFile.MediaStorageId.Value);
                    //mediaFile.MediaStorageId = null;
                    //mediaFile.MediaStorage = null;

                    _mediaFileRepo.Update(mediaFile);
                }
                catch { }

                context.ShrinkDatabase = true;
            }
        }

        public void Receive(MediaMoverContext context, MediaFile mediaFile, Stream stream)
        {
            Guard.NotNull(context, nameof(context));
            Guard.NotNull(mediaFile, nameof(mediaFile));

            // Store data for later bulk commit
            if (stream != null && stream.Length > 0)
            {
                // Requires AutoDetectChanges set to true or remove explicit entity detaching
                Save(mediaFile, MediaStorageItem.FromStream(stream));
            }
        }

        public async Task ReceiveAsync(MediaMoverContext context, MediaFile mediaFile, Stream stream)
        {
            Guard.NotNull(context, nameof(context));
            Guard.NotNull(mediaFile, nameof(mediaFile));

            // Store data for later bulk commit
            if (stream != null && stream.Length > 0)
            {
                // Requires AutoDetectChanges set to true or remove explicit entity detaching
                await SaveAsync(mediaFile, MediaStorageItem.FromStream(stream));
            }
        }

        public void OnCompleted(MediaMoverContext context, bool succeeded)
        {
            // nothing to do
        }
    }
}
