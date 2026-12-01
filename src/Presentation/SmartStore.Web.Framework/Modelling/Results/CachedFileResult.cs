using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SmartStore.Core.IO;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Sends a file that browsers and proxies may cache, with an ETag and a Last-Modified date.
    /// ASP.NET Core's <see cref="FileStreamResult"/> answers HEAD, If-None-Match (304), If-Range and single byte
    /// ranges (206); a request for several ranges gets the whole file.
    /// </summary>
    public class CachedFileResult : IActionResult
    {
        private readonly Func<Stream> _streamFactory;

        #region Ctor

        public CachedFileResult(string path, string contentType = null)
            : this(GetFileInfo(path), contentType)
        {
        }

        public CachedFileResult(FileInfo file, string contentType = null)
        {
            Guard.NotNull(file, nameof(file));

            if (!file.Exists)
            {
                throw new FileNotFoundException(file.FullName);
            }

            _streamFactory = file.OpenRead;
            ContentType = contentType.NullEmpty() ?? MimeTypes.MapNameToMimeType(file.Name);
            FileLength = file.Length;
            LastModifiedUtc = file.LastWriteTimeUtc;
        }

        public CachedFileResult(IFile file, string contentType = null)
        {
            Guard.NotNull(file, nameof(file));

            if (!file.Exists)
            {
                throw new FileNotFoundException(file.Path);
            }

            _streamFactory = file.OpenRead;
            ContentType = contentType.NullEmpty() ?? MimeTypes.MapNameToMimeType(file.Name);
            FileLength = file.Size;
            LastModifiedUtc = file.LastUpdated;
        }

        public CachedFileResult(string contentType, DateTime lastModifiedUtc, Func<Stream> factory, long? fileLength = null)
        {
            Guard.NotNull(factory, nameof(factory));
            Guard.NotEmpty(contentType, nameof(contentType));

            _streamFactory = factory;
            ContentType = contentType;
            FileLength = fileLength;
            LastModifiedUtc = lastModifiedUtc;
        }

        public CachedFileResult(string contentType, DateTime lastModifiedUtc, Func<byte[]> factory, long? fileLength = null)
        {
            Guard.NotNull(factory, nameof(factory));
            Guard.NotEmpty(contentType, nameof(contentType));

            _streamFactory = () => new MemoryStream(factory(), false);
            ContentType = contentType;
            FileLength = fileLength;
            LastModifiedUtc = lastModifiedUtc;
        }

        private static FileInfo GetFileInfo(string path)
        {
            Guard.NotEmpty(path, nameof(path));

            if (!PathHelper.IsAbsolutePhysicalPath(path))
            {
                path = CommonHelper.MapPath(path);
            }

            return new FileInfo(path);
        }

        #endregion

        #region Properties

        public string ContentType { get; private set; }

        public long? FileLength { get; set; }

        public DateTime LastModifiedUtc { get; set; }

        public TimeSpan MaxAge { get; set; } = TimeSpan.FromDays(7);

        /// <summary>
        /// If not set, will be auto-generated based on <see cref="LastModifiedUtc"/> property.
        /// </summary>
        public string ETag { get; set; }

        /// <summary>
        /// A callback that will be invoked on successful result execution
        /// </summary>
        public Action OnExecuted { get; set; }

        #endregion

        public async Task ExecuteResultAsync(ActionContext context)
        {
            // Use 1 second resolution, and never a date in the future (a Last-Modified header cannot be).
            var utcNow = DateTime.UtcNow;
            var lastModified = new DateTime(LastModifiedUtc.Year, LastModifiedUtc.Month, LastModifiedUtc.Day,
                LastModifiedUtc.Hour, LastModifiedUtc.Minute, LastModifiedUtc.Second, 0, DateTimeKind.Utc);

            if (lastModified > utcNow)
            {
                lastModified = new DateTime(utcNow.Ticks - (utcNow.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
            }

            LastModifiedUtc = lastModified;

            if (ETag.IsEmpty())
            {
                ETag = GenerateETag(lastModified);
            }

            // Proxy and browser can cache the response; how often the browser checks that it has the latest version.
            context.HttpContext.Response.Headers.CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = MaxAge,
                MustRevalidate = true,
                ProxyRevalidate = true
            }.ToString();

            var result = new FileStreamResult(_streamFactory(), ContentType)
            {
                EnableRangeProcessing = true,
                LastModified = lastModified,
                EntityTag = new EntityTagHeaderValue(ETag)
            };

            await result.ExecuteResultAsync(context);

            // Finish: invoke the optional callback
            OnExecuted?.Invoke();
        }

        private static string GenerateETag(DateTime lastModified)
        {
            // Hex of the 64-bit FILETIME stamp, quoted (a strong ETag).
            return "\"" + lastModified.ToFileTime().ToString("X8", System.Globalization.CultureInfo.InvariantCulture) + "\"";
        }
    }
}
