using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using SmartStore.Core.Themes;

namespace SmartStore.Web.Framework.Theming
{
    /// <summary>
    /// Serves the app's files and keeps theme inheritance: a theme file that a child theme does not have
    /// is served from its base theme (and so on up the chain), at the child theme's path.
    /// </summary>
    /// <remarks>
    /// Replaces the former VirtualPathProvider chain (ThemingVirtualPathProvider and InheritedVirtualThemeFile).
    /// The result depends only on the requested path, not on the request, so Razor can cache compiled views by path.
    /// </remarks>
    public class ThemeFileProvider : IFileProvider
    {
        private readonly IFileProvider _inner;
        private readonly IThemeRegistry _themeRegistry;

        public ThemeFileProvider(IFileProvider inner, IThemeRegistry themeRegistry)
        {
            Guard.NotNull(inner, nameof(inner));
            Guard.NotNull(themeRegistry, nameof(themeRegistry));

            _inner = inner;
            _themeRegistry = themeRegistry;
        }

        public IFileInfo GetFileInfo(string subpath)
        {
            IFileInfo file = null;

            foreach (var path in GetCandidatePaths(subpath))
            {
                file = _inner.GetFileInfo(path);
                if (file.Exists)
                {
                    return file;
                }
            }

            return file ?? _inner.GetFileInfo(subpath);
        }

        public IDirectoryContents GetDirectoryContents(string subpath)
        {
            return _inner.GetDirectoryContents(subpath);
        }

        public IChangeToken Watch(string filter)
        {
            var paths = GetCandidatePaths(filter).ToList();
            if (paths.Count <= 1)
            {
                return _inner.Watch(filter);
            }

            // A file added to the child theme, or changed in a base theme, changes what this path serves.
            return new CompositeChangeToken(paths.Select(_inner.Watch).ToList());
        }

        /// <summary>
        /// The paths to look for <paramref name="subpath"/> at, in order: itself, then the same file in each base theme.
        /// </summary>
        private IEnumerable<string> GetCandidatePaths(string subpath)
        {
            if (subpath.IsEmpty())
            {
                yield break;
            }

            var appRelative = "~" + subpath.EnsureStartsWith("/");
            if (!ThemeHelper.PathIsInheritableThemeFile(appRelative))
            {
                yield return subpath;
                yield break;
            }

            ThemeHelper.TokenizePath(appRelative, out var themeName, out var relativePath, out _);
            var basePath = ThemeHelper.ThemesBasePath.TrimStart('~');

            var theme = _themeRegistry.GetThemeManifest(themeName);
            if (theme == null)
            {
                yield return subpath;
                yield break;
            }

            while (theme != null)
            {
                yield return basePath + theme.ThemeName + "/" + relativePath;
                theme = theme.BaseTheme;
            }
        }
    }
}
