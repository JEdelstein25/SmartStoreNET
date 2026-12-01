using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using NUglify;
using SmartStore.Web.Framework.Theming.Assets;

namespace SmartStore.Web.Framework.Bundling
{
    /// <summary>
    /// Serves the bundles of <see cref="BundleCollection"/> at their paths: the files concatenated in order,
    /// Sass files compiled, relative CSS urls made absolute, and minified when <see cref="AssetOptimization"/> is on.
    /// </summary>
    /// <remarks>
    /// Replaces the bundle handler of ASP.NET Web Optimization (MVC 5) and BundleTransformer's transforms.
    /// Bundles without Sass are kept in <see cref="IMemoryCache"/> until one of their files changes;
    /// Sass files are cached by <see cref="IAssetCache"/>, per theme and store.
    /// </remarks>
    public class BundleMiddleware
    {
        private static readonly Regex s_cssUrl = new Regex(@"url\(\s*(['""]?)(?<url>[^'"")]+)\1\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly RequestDelegate _next;
        private readonly BundleCollection _bundles;
        private readonly IMemoryCache _memoryCache;
        private readonly AssetFileProvider _fileProvider;

        public BundleMiddleware(RequestDelegate next, BundleCollection bundles, IMemoryCache memoryCache, AssetFileProvider fileProvider)
        {
            _next = next;
            _bundles = bundles;
            _memoryCache = memoryCache;
            _fileProvider = fileProvider;
        }

        public async Task Invoke(HttpContext context)
        {
            var bundle = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
                ? _bundles.GetBundleFor(context.Request.Path.Value)
                : null;

            if (bundle == null)
            {
                await _next(context);
                return;
            }

            var minify = AssetOptimization.IsEnabled(context.RequestServices);
            var hasSass = bundle.Files.Any(IsSass);
            string content;

            if (hasSass)
            {
                content = BuildContent(bundle, minify, context);
            }
            else
            {
                content = _memoryCache.GetOrCreate($"sm:bundle:{bundle.Path}:{minify}", entry =>
                {
                    entry.AddExpirationToken(new CompositeChangeToken(bundle.Files.Select(x => _fileProvider.Watch(x.TrimStart('~'))).ToList()));
                    return BuildContent(bundle, minify, context);
                });
            }

            context.Response.ContentType = bundle.Type == BundleType.Script
                ? "text/javascript; charset=utf-8"
                : "text/css; charset=utf-8";
            context.Response.Headers.CacheControl = "no-cache";

            await WriteWithETagAsync(context, content);
        }

        private string BuildContent(Bundle bundle, bool minify, HttpContext context)
        {
            var sb = new StringBuilder();
            var pathBase = context.Request.PathBase.Value ?? string.Empty;

            foreach (var file in bundle.Files)
            {
                string content;

                if (IsSass(file))
                {
                    content = context.RequestServices.GetRequiredService<StylesheetCompiler>().Compile(file, minify);
                }
                else
                {
                    var path = file.TrimStart('~');
                    var minPath = minify ? GetMinifiedPath(path) : null;
                    var preMinified = minPath != null && _fileProvider.GetFileInfo(minPath).Exists;

                    content = ReadFile(preMinified ? minPath : path);
                    if (content == null)
                    {
                        throw new FileNotFoundException($"File '{file}' of bundle '{bundle.Path}' does not exist.", file);
                    }

                    if (minify && !preMinified && !IsMinified(path))
                    {
                        content = Minify(content, bundle.Type);
                    }
                }

                if (bundle.Type == BundleType.Stylesheet)
                {
                    content = RewriteCssUrls(content, pathBase + file.TrimStart('~'));
                }

                sb.Append(content);
                // A script without a final semicolon or newline must not run into the next one.
                sb.Append(bundle.Type == BundleType.Script ? "\n;\n" : "\n");
            }

            return sb.ToString();
        }

        private string ReadFile(string path)
        {
            var file = _fileProvider.GetFileInfo(path);
            if (!file.Exists || file.IsDirectory)
            {
                return null;
            }

            using (var reader = new StreamReader(file.CreateReadStream(), Encoding.UTF8, true))
            {
                return reader.ReadToEnd();
            }
        }

        private static string Minify(string content, BundleType type)
        {
            var result = type == BundleType.Script ? Uglify.Js(content) : Uglify.Css(content);

            // Serve the file as written rather than half-minified.
            return result.HasErrors ? content : result.Code;
        }

        /// <summary>
        /// Makes the relative urls in <paramref name="css"/> absolute, as seen from the file at <paramref name="cssPath"/>.
        /// A bundle is served from another folder than its files, so "images/a.png" would not resolve otherwise.
        /// </summary>
        internal static string RewriteCssUrls(string css, string cssPath)
        {
            var baseUri = new Uri("http://localhost" + cssPath.EnsureStartsWith("/"));

            return s_cssUrl.Replace(css, match =>
            {
                var url = match.Groups["url"].Value.Trim();
                if (url.StartsWith("/") || url.StartsWith("#") || url.Contains(':'))
                {
                    // Absolute, fragment, data: or a full URL.
                    return match.Value;
                }

                var resolved = new Uri(baseUri, url);
                return $"url(\"{resolved.PathAndQuery}{resolved.Fragment}\")";
            });
        }

        internal static async Task WriteWithETagAsync(HttpContext context, string content)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            string etag;
            using (var sha = SHA256.Create())
            {
                etag = "\"" + Convert.ToHexString(sha.ComputeHash(bytes), 0, 16) + "\"";
            }

            context.Response.Headers.ETag = etag;

            if (context.Request.Headers.IfNoneMatch.Contains(etag))
            {
                context.Response.StatusCode = StatusCodes.Status304NotModified;
                return;
            }

            context.Response.ContentLength = bytes.Length;
            if (!HttpMethods.IsHead(context.Request.Method))
            {
                await context.Response.Body.WriteAsync(bytes, 0, bytes.Length);
            }
        }

        private static bool IsSass(string path)
        {
            return path.EndsWith(".scss", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".sass", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMinified(string path)
        {
            return Path.GetFileNameWithoutExtension(path).EndsWith(".min", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetMinifiedPath(string path)
        {
            if (IsMinified(path))
            {
                return null;
            }

            var extension = Path.GetExtension(path);
            return path.Substring(0, path.Length - extension.Length) + ".min" + extension;
        }
    }
}
