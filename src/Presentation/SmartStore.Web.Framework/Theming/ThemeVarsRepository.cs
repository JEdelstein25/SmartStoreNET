using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using SmartStore.Core.Caching;
using SmartStore.Core.Themes;
using SmartStore.Services.Themes;

namespace SmartStore.Web.Framework.Theming
{
    internal class ThemeVarsRepository
    {
        private static readonly Regex s_keyWhitelist = new Regex(@"^[a-zA-Z0-9_-]+$", RegexOptions.Compiled);
        private static readonly Regex s_valueBlacklist = new Regex(@"[:;]+", RegexOptions.Compiled);
        private static readonly Regex s_valueSassVars = new Regex(@"[$][a-zA-Z0-9_-]+", RegexOptions.Compiled);
        private static readonly Regex s_valueLessVars = new Regex(@"[@][a-zA-Z0-9_-]+", RegexOptions.Compiled);
        //private static readonly Regex s_valueWhitelist = new Regex(@"^[#@]?[a-zA-Z0-9""' _\.,-]*$");

        const string SassVarPrefix = "$";

        private readonly IThemeVariablesService _themeVarService;
        private readonly ICacheManager _cacheManager;
        private readonly HttpContext _httpContext;

        /// <param name="httpContext">The current request, or <c>null</c>. A style validation request (<c>?validate</c>) bypasses the cache.</param>
        public ThemeVarsRepository(IThemeVariablesService themeVarService, ICacheManager cacheManager, HttpContext httpContext)
        {
            _themeVarService = themeVarService;
            _cacheManager = cacheManager;
            _httpContext = httpContext;
        }

        public string GetPreprocessorCss(string extension, string themeName, int storeId)
        {
            Guard.NotEmpty(themeName, nameof(themeName));
            Guard.IsPositive(storeId, nameof(storeId));

            return Transform(GetVariables(GetRawVariables(themeName, storeId)));
        }

        /// <summary>
        /// The default values of the theme's variables (from its theme.config), without the values stored in the database.
        /// Used before the shop is installed.
        /// </summary>
        public static string GetDefaultPreprocessorCss(ThemeManifest theme)
        {
            Guard.NotNull(theme, nameof(theme));

            var rawVars = new ExpandoObject();
            var dict = (IDictionary<string, object>)rawVars;
            foreach (var v in theme.Variables.Values)
            {
                dict[v.Name] = v.DefaultValue;
            }

            return Transform(GetVariables(rawVars));
        }

        private static IDictionary<string, string> GetVariables(ExpandoObject rawVars)
        {
            var result = new Dictionary<string, string>();

            foreach (var v in rawVars)
            {
                string key = v.Key;

                if (v.Value == null || !s_keyWhitelist.IsMatch(key))
                    continue;

                string value = v.Value.ToString();

                if (s_valueBlacklist.IsMatch(value))
                    continue;

                //if (!s_valueWhitelist.IsMatch(value))
                //    continue;

                result.Add(key, value);
            }

            return result;
        }

        internal virtual ExpandoObject GetRawVariables(string themeName, int storeId)
        {
            bool validationMode = ThemeHelper.IsStyleValidationRequest(_httpContext);

            if (validationMode)
            {
                // Return uncached fresh data (the variables is not nuked yet)
                return GetRawVariablesCore(themeName, storeId);
            }
            else
            {
                // FrameworkCacheConsumer evicts this key when a theme variable of the theme and store changes.
                string cacheKey = FrameworkCacheConsumer.BuildThemeVarsCacheKey(themeName, storeId);
                return _cacheManager.Get(cacheKey, () => GetRawVariablesCore(themeName, storeId));
            }
        }

        private ExpandoObject GetRawVariablesCore(string themeName, int storeId)
        {
            return _themeVarService.GetThemeVariables(themeName, storeId) ?? new ExpandoObject();
        }

        private static string Transform(IDictionary<string, string> parameters)
        {
            if (parameters.Count == 0)
                return string.Empty;

            var prefix = SassVarPrefix;

            var sb = new StringBuilder();
            foreach (var parameter in parameters.Where(kvp => kvp.Value.HasValue()))
            {
                sb.AppendFormat("{0}{1}: {2};\n", prefix, parameter.Key, parameter.Value);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Checks whether the passed SASS value is a valid, displayable HTML color,
        /// e.g.: "lighten($red, 20%)" would return <c>false</c>.
        /// </summary>
        /// <param name="value">The SASS value to test</param>
        /// <remarks>
        /// We need this helper during theme configuration: we just can't render
        /// color pickers for color values containing var references or SASS functions.
        /// </remarks>
        internal static bool IsValidColor(string value)
        {
            if (value.IsEmpty())
            {
                return true;
            }

            if (s_valueSassVars.IsMatch(value))
            {
                return false;
            }

            if (value[0] == '#' || value.StartsWith("rgb(") || value.StartsWith("rgba(") || value.StartsWith("hsl(") || value.StartsWith("hsla("))
            {
                return true;
            }

            // Let pass all color names (red, blue etc.), but reject functions, e.g. "lighten(#fff, 10%)"
            return !value.Contains("(");
        }
    }

}
