using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Themes;
using SmartStore.Services.Themes;
using SmartStore.Utilities.Threading;

namespace SmartStore.Web.Framework.Theming.Assets
{
    /// <summary>
    /// Compiles a Sass stylesheet for the current request: with the working theme's variables,
    /// reading theme files from the working theme up its base themes, and through the disk cache.
    /// </summary>
    /// <remarks>
    /// Replaces BundleTransformer's SassTranslator and asset handler (CssHttpHandler).
    /// </remarks>
    public class StylesheetCompiler
    {
        private readonly ISassCompiler _sassCompiler;
        private readonly IAssetCache _assetCache;
        private readonly IThemeContext _themeContext;
        private readonly IStoreContext _storeContext;
        private readonly IThemeRegistry _themeRegistry;
        private readonly IThemeVariablesService _themeVarService;
        private readonly ICacheManager _cacheManager;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public StylesheetCompiler(
            ISassCompiler sassCompiler,
            IAssetCache assetCache,
            IThemeContext themeContext,
            IStoreContext storeContext,
            IThemeRegistry themeRegistry,
            IThemeVariablesService themeVarService,
            ICacheManager cacheManager,
            IHttpContextAccessor httpContextAccessor)
        {
            _sassCompiler = sassCompiler;
            _assetCache = assetCache;
            _themeContext = themeContext;
            _storeContext = storeContext;
            _themeRegistry = themeRegistry;
            _themeVarService = themeVarService;
            _cacheManager = cacheManager;
            _httpContextAccessor = httpContextAccessor;
        }

        /// <summary>
        /// Returns the CSS of the Sass file at <paramref name="path"/> (app-rooted or app-relative).
        /// A style validation request (<c>?validate</c>) compiles without the cache.
        /// </summary>
        /// <exception cref="DartSassHost.SassCompilationException">The stylesheet has an error.</exception>
        public string Compile(string path, bool minify)
        {
            Guard.NotEmpty(path, nameof(path));

            var appRelativePath = ThemeHelper.ToAppRelative(path);
            var validationMode = ThemeHelper.IsStyleValidationRequest(_httpContextAccessor.HttpContext);
            var isAdmin = appRelativePath.StartsWith("~/Administration/", StringComparison.OrdinalIgnoreCase);

            var theme = _themeContext.CurrentTheme;
            var themeVars = GetThemeVars(theme);
            var variablesHash = Hash(themeVars + "|" + minify + "|" + isAdmin);

            if (!validationMode)
            {
                var entry = _assetCache.GetAsset(appRelativePath, variablesHash);
                if (entry != null)
                {
                    return entry.Content;
                }
            }

            using (KeyedLock.Lock("StylesheetCompiler:" + appRelativePath))
            {
                if (!validationMode)
                {
                    // Another request may have compiled it while this one waited.
                    var entry = _assetCache.GetAsset(appRelativePath, variablesHash);
                    if (entry != null)
                    {
                        return entry.Content;
                    }
                }

                var context = new SassCompileContext
                {
                    ThemeVars = () => themeVars,
                    IsAdmin = isAdmin,
                    MapPath = x => MapThemePath(x, theme)
                };

                var result = _sassCompiler.Compile(appRelativePath.TrimStart('~'), context, minify);

                if (!validationMode)
                {
                    _assetCache.InsertAsset(appRelativePath, result.Dependencies, result.Css, variablesHash);
                }

                return result.Css;
            }
        }

        private string GetThemeVars(ThemeManifest theme)
        {
            if (theme == null)
            {
                return string.Empty;
            }

            var repo = new ThemeVarsRepository(_themeVarService, _cacheManager, _httpContextAccessor.HttpContext);
            return repo.GetPreprocessorCss(".scss", theme.ThemeName, _storeContext.CurrentStore.Id);
        }

        /// <summary>
        /// Maps a file in a theme that the working theme inherits (or is) to the same file in the working theme,
        /// which the theme file provider serves from the first theme up the chain that has it.
        /// "~/Themes/Flex/Content/_custom.scss" reads FlexBlack's _custom.scss while FlexBlack, a child of Flex, is the working theme.
        /// </summary>
        internal string MapThemePath(string path, ThemeManifest theme)
        {
            var appRelative = ThemeHelper.ToAppRelative(path);
            if (theme == null || !ThemeHelper.PathIsInheritableThemeFile(appRelative))
            {
                return path;
            }

            ThemeHelper.TokenizePath(appRelative, out var requestedTheme, out var relativePath, out _);

            if (requestedTheme.Equals(theme.ThemeName, StringComparison.OrdinalIgnoreCase)
                || !_themeRegistry.IsChildThemeOf(theme.ThemeName, requestedTheme))
            {
                return path;
            }

            return ThemeHelper.ThemesBasePath.TrimStart('~') + theme.ThemeName + "/" + relativePath;
        }

        private static string Hash(string value)
        {
            using (var sha = SHA256.Create())
            {
                return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(value)), 0, 16);
            }
        }
    }
}
