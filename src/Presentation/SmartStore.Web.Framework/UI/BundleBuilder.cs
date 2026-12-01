using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Themes;
using SmartStore.Web.Framework.Bundling;

namespace SmartStore.Web.Framework.UI
{
    public interface IBundleBuilder
    {
        /// <summary>
        /// Renders the script or link tags for <paramref name="files"/> (app-relative paths, such as "~/Scripts/a.js"):
        /// one tag for a bundle of all files while bundling is on, else one tag per file.
        /// </summary>
        /// <param name="enableBundling">Whether to bundle; <c>null</c> follows <see cref="AssetOptimization"/>.</param>
        string Build(BundleType type, IEnumerable<string> files, bool? enableBundling = null);
    }

    public class BundleBuilder : IBundleBuilder
    {
        private readonly IServiceProvider _services;
        private readonly BundleCollection _bundles;
        private readonly IHttpContextAccessor _httpContextAccessor;

        /// <param name="services">Resolves the store, work and theme contexts, which read the database, only once the shop is installed.</param>
        public BundleBuilder(
            IServiceProvider services,
            BundleCollection bundles,
            IHttpContextAccessor httpContextAccessor)
        {
            _services = services;
            _bundles = bundles;
            _httpContextAccessor = httpContextAccessor;
        }

        public string Build(BundleType type, IEnumerable<string> files, bool? enableBundling = null)
        {
            if (files == null || !files.Any())
                return string.Empty;

            var httpContext = _httpContextAccessor.HttpContext;
            var pathBase = httpContext?.Request.PathBase.Value ?? string.Empty;

            IEnumerable<string> urls;
            if (enableBundling ?? (httpContext == null || AssetOptimization.IsEnabled(httpContext.RequestServices)))
            {
                var bundleVirtualPath = GetBundleVirtualPath(type, files);
                var bundle = _bundles.GetOrAdd(bundleVirtualPath, path => new Bundle(path, type).Include(files.ToArray()));
                urls = new[] { bundle.Path };
            }
            else
            {
                urls = files.Select(Bundle.NormalizePath).Distinct(StringComparer.OrdinalIgnoreCase);
            }

            var format = type == BundleType.Script
                ? "<script src=\"{0}\"></script>"
                : "<link href=\"{0}\" rel=\"stylesheet\" type=\"text/css\" />";

            return string.Join(Environment.NewLine, urls.Select(x => format.FormatInvariant(WebUtility.HtmlEncode(pathBase + x.TrimStart('~')))));
        }

        protected virtual string GetBundleVirtualPath(BundleType type, IEnumerable<string> files)
        {
            if (files == null || !files.Any())
                throw new ArgumentException("parts");

            var prefix = type == BundleType.Stylesheet ? "~/bundles/css/" : "~/bundles/js/";

            string hash;
            using (var sha = SHA256.Create())
            {
                var input = sha.ComputeHash(Encoding.Unicode.GetBytes(string.Join(",", files) + ","));
                hash = WebEncoders.Base64UrlEncode(input);
            }

            // append StoreId & ThemeName to hash in order to vary cache by store/theme combination (none before install)
            if (type == BundleType.Stylesheet
                && DataSettings.DatabaseIsInstalled()
                && !_services.GetRequiredService<IWorkContext>().IsAdmin
                && files.Any(x => x.EndsWith(".scss", StringComparison.OrdinalIgnoreCase)))
            {
                hash += "-s" + _services.GetRequiredService<IStoreContext>().CurrentStore.Id;
                hash += "-t" + _services.GetRequiredService<IThemeContext>().CurrentTheme.ThemeName;
            }

            // Base64Url and theme names (folder names) are valid in a URL path.
            return prefix + hash;
        }
    }
}
