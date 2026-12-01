using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SmartStore.Core;
using SmartStore.Core.Domain.Themes;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;
using SmartStore.Core.Themes;
using SmartStore.Utilities.Threading;

namespace SmartStore.Web.Framework.Theming.Assets
{
    /// <summary>
    /// Keeps compiled stylesheets on disk in the tenant folder ("App_Data/Tenants/{tenant}/AssetCache"),
    /// one directory per stylesheet, theme and store.
    /// </summary>
    /// <remarks>
    /// An entry is valid while the files it was compiled from are unchanged (a hash of their name, size and
    /// modification time, read through the theme file provider) and the caller's <c>variablesHash</c> matches.
    /// The theme variables are part of that hash, so changing one makes the entry stale without the former
    /// HttpRuntime.Cache eviction observer.
    /// </remarks>
    public class DefaultAssetCache : IAssetCache
    {
        public static readonly IAssetCache Null = new NullCache();

        private const string DepsFileName = "asset.dependencies";
        private const string HashFileName = "asset.hash";
        private const string ContentFileName = "asset.css";

        private readonly bool _isEnabled;
        private readonly IApplicationEnvironment _env;
        private readonly IThemeContext _themeContext;
        private readonly IStoreContext _storeContext;
        private readonly IThemeRegistry _themeRegistry;
        private readonly IFileProvider _fileProvider;

        private VirtualFolder _cacheFolder;

        public DefaultAssetCache(
            ThemeSettings themeSettings,
            IWebHostEnvironment hostEnvironment,
            IApplicationEnvironment env,
            IThemeContext themeContext,
            IStoreContext storeContext,
            IThemeRegistry themeRegistry,
            AssetFileProvider fileProvider)
        {
            _isEnabled = themeSettings.AssetCachingEnabled == 2 || (themeSettings.AssetCachingEnabled == 0 && !hostEnvironment.IsDevelopment());
            _env = env;
            _themeContext = themeContext;
            _storeContext = storeContext;
            _themeRegistry = themeRegistry;
            _fileProvider = fileProvider;

            Logger = NullLogger.Instance;
        }

        public ILogger Logger { get; set; }

        public IVirtualFolder CacheFolder
        {
            get
            {
                if (_cacheFolder == null)
                {
                    _cacheFolder = new VirtualFolder(
                        _env.TenantFolder.GetVirtualPath("AssetCache"),
                        _env.TenantFolder.VirtualPathProvider,
                        Logger);
                }

                return _cacheFolder;
            }
        }

        public CachedAssetEntry GetAsset(string virtualPath, string variablesHash)
        {
            if (!_isEnabled)
                return null;

            Guard.NotEmpty(virtualPath, nameof(virtualPath));

            var cacheDirectoryName = ResolveCacheDirectoryName(virtualPath, out var themeName, out var storeId);

            if (!CacheFolder.DirectoryExists(cacheDirectoryName))
                return null;

            try
            {
                var deps = ParseFileContent(CacheFolder.ReadFile(CacheFolder.Combine(cacheDirectoryName, DepsFileName))).ToList();
                var lastHash = CacheFolder.ReadFile(CacheFolder.Combine(cacheDirectoryName, HashFileName));
                var currentHash = deps.Count > 0 ? ComputeHash(deps, variablesHash) : null;
                var content = currentHash != null && currentHash == lastHash?.Trim()
                    ? CacheFolder.ReadFile(CacheFolder.Combine(cacheDirectoryName, ContentFileName))
                    : null;

                if (content == null)
                {
                    Logger.DebugFormat("Invalidating cached asset for '{0}' because it is not valid anymore.", virtualPath);
                    using (KeyedLock.Lock(BuildLockKey(cacheDirectoryName)))
                    {
                        CacheFolder.TryDeleteDirectory(cacheDirectoryName);
                    }

                    return null;
                }

                return new CachedAssetEntry
                {
                    Content = content,
                    HashCode = currentHash,
                    OriginalVirtualPath = virtualPath,
                    VirtualPathDependencies = deps,
                    PhysicalPath = CacheFolder.MapPath(cacheDirectoryName),
                    ThemeName = themeName,
                    StoreId = storeId
                };
            }
            catch (Exception ex)
            {
                Logger.ErrorFormat(ex, "Error while resolving asset '{0}' from the asset cache.", virtualPath);
                return null;
            }
        }

        public CachedAssetEntry InsertAsset(string virtualPath, IEnumerable<string> virtualPathDependencies, string content, string variablesHash)
        {
            if (!_isEnabled)
                return null;

            Guard.NotEmpty(virtualPath, nameof(virtualPath));
            Guard.NotEmpty(content, nameof(content));

            var cacheDirectoryName = ResolveCacheDirectoryName(virtualPath, out var themeName, out var storeId);

            using (KeyedLock.Lock(BuildLockKey(cacheDirectoryName)))
            {
                try
                {
                    CacheFolder.CreateDirectory(cacheDirectoryName);

                    var deps = ResolveVirtualPathDependencies(virtualPath, virtualPathDependencies, themeName);
                    var currentHash = ComputeHash(deps, variablesHash);

                    CacheFolder.CreateTextFile(CacheFolder.Combine(cacheDirectoryName, ContentFileName), content);
                    CacheFolder.CreateTextFile(CacheFolder.Combine(cacheDirectoryName, DepsFileName), string.Join(Environment.NewLine, deps));
                    CacheFolder.CreateTextFile(CacheFolder.Combine(cacheDirectoryName, HashFileName), currentHash);

                    Logger.DebugFormat("Succesfully inserted asset '{0}' to cache.", virtualPath);

                    return new CachedAssetEntry
                    {
                        Content = content,
                        HashCode = currentHash,
                        OriginalVirtualPath = virtualPath,
                        VirtualPathDependencies = deps,
                        PhysicalPath = CacheFolder.MapPath(cacheDirectoryName),
                        ThemeName = themeName,
                        StoreId = storeId
                    };
                }
                catch (Exception ex)
                {
                    Logger.ErrorFormat(ex, "Error while inserting asset '{0}' to the asset cache.", virtualPath);
                    CacheFolder.TryDeleteDirectory(cacheDirectoryName);
                }
            }

            return null;
        }

        public void Clear()
        {
            if (_env.TenantFolder.DirectoryExists("AssetCache"))
            {
                _env.TenantFolder.TryDeleteDirectory("AssetCache");
            }
        }

        public bool InvalidateAsset(string virtualPath)
        {
            Guard.NotEmpty(virtualPath, nameof(virtualPath));

            var cacheDirectoryName = ResolveCacheDirectoryName(virtualPath, out _, out _);

            using (KeyedLock.Lock(BuildLockKey(cacheDirectoryName)))
            {
                return CacheFolder.DirectoryExists(cacheDirectoryName) && CacheFolder.TryDeleteDirectory(cacheDirectoryName);
            }
        }

        private static string BuildLockKey(string dirName)
        {
            return "AssetCache.Dir." + dirName;
        }

        private List<string> ResolveVirtualPathDependencies(string virtualPath, IEnumerable<string> deps, string themeName)
        {
            var list = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var d in (deps ?? Enumerable.Empty<string>()).Concat(new[] { virtualPath }))
            {
                list.Add(ThemeHelper.ToAppRelative(d.EnsureStartsWith("/").Replace("/~/", "~/")));
            }

            // Add all theme.config files in the theme hierarchy chain
            var manifest = themeName.HasValue() ? _themeRegistry.GetThemeManifest(themeName) : null;
            while (manifest != null)
            {
                list.Add(ThemeHelper.ThemesBasePath + manifest.ThemeName + "/theme.config");
                manifest = manifest.BaseTheme;
            }

            return list.ToList();
        }

        /// <summary>
        /// A hash of the dependency files as the theme file provider serves them (so a file added
        /// to a child theme changes it) and of <paramref name="variablesHash"/>.
        /// </summary>
        private string ComputeHash(IEnumerable<string> deps, string variablesHash)
        {
            var sb = new StringBuilder(variablesHash).Append('|');

            foreach (var dep in deps)
            {
                var file = _fileProvider.GetFileInfo(dep.TrimStart('~'));
                sb.Append(dep).Append('|');
                if (file.Exists)
                {
                    sb.Append(file.LastModified.UtcTicks).Append('|').Append(file.Length);
                }
                sb.Append(';');
            }

            using (var sha = SHA256.Create())
            {
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())), 0, 16);
            }
        }

        private string ResolveCacheDirectoryName(string virtualPath, out string themeName, out int storeId)
        {
            themeName = null;
            storeId = 0;

            virtualPath = ThemeHelper.ToAppRelative(virtualPath);

            // Build a dir name: ~/Themes/Flex/Content/theme.scss > themes-flex-content-theme.scss-flex-1
            var folderName = virtualPath.TrimStart('~', '/', '\\')
                .Replace('/', '-')
                .Replace('\\', '-');

            if (ThemeHelper.PathIsInheritableThemeFile(virtualPath))
            {
                themeName = _themeContext.CurrentTheme.ThemeName;
                storeId = _storeContext.CurrentStore.Id;
                folderName += "-" + themeName + "-" + storeId;
            }

            return folderName.ToLowerInvariant();
        }

        private static IEnumerable<string> ParseFileContent(string content)
        {
            if (content.IsEmpty())
                return Enumerable.Empty<string>();

            return content
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.HasValue())
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        class NullCache : IAssetCache
        {
            public void Clear()
            {
            }

            public CachedAssetEntry GetAsset(string virtualPath, string variablesHash)
            {
                return null;
            }

            public CachedAssetEntry InsertAsset(string virtualPath, IEnumerable<string> virtualPathDependencies, string content, string variablesHash)
            {
                return null;
            }

            public bool InvalidateAsset(string virtualPath)
            {
                return false;
            }
        }
    }
}
