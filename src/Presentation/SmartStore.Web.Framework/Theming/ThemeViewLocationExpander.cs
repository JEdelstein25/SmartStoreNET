using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Themes;
using SmartStore.Services.Common;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Theming
{
    /// <summary>
    /// Finds views in the current theme, its base themes, the app's views and the area (plugin) folders,
    /// in the order the former ThemeableRazorViewEngine searched them.
    /// </summary>
    /// <remarks>
    /// The view engine caches each lookup by view name, controller, area and the values this expander adds
    /// (theme, admin, mobile and language), which replaces the former two-level view location cache.
    /// The expander builds the whole location list, so it ignores the formats in <see cref="RazorViewEngineOptions"/>.
    /// A child theme falls back to its base theme's views because the chain of themes is part of the list.
    /// </remarks>
    public class ThemeViewLocationExpander : IViewLocationExpander
    {
        private const string ThemeKey = "theme";
        private const string AdminKey = "admin";
        private const string MobileKey = "mobile";
        private const string LanguageKey = "lang";
        private const string ThemeToken = "{theme}";

        // {0}: view, {1}: controller, {2}: area (as in RazorViewEngineOptions), {theme}: a theme of the current chain.
        private static readonly string[] _locationFormats = new[]
        {
            "/Themes/{theme}/Views/{1}/{0}",
            "/Views/{1}/{0}",
            "/Themes/{theme}/Views/Shared/{0}",
            "/Views/Shared/{0}"
        };

        private readonly string[] _areaLocationFormats;
        private readonly bool _enableLocalizedViews;

        public ThemeViewLocationExpander()
            : this(
                  CommonHelper.GetAppSetting<string>("sm:AreaBasePaths", "~/Plugins/").Split(','),
                  CommonHelper.GetAppSetting<bool>("sm:EnableLocalizedViews", false))
        {
        }

        /// <param name="areaBasePaths">Folders that contain one folder per area, such as <c>~/Plugins/</c>.</param>
        /// <param name="enableLocalizedViews">Also search views for the working language, such as <c>Index.de.cshtml</c>.</param>
        public ThemeViewLocationExpander(IEnumerable<string> areaBasePaths, bool enableLocalizedViews)
        {
            _areaLocationFormats = areaBasePaths
                .Select(x => x.Trim().TrimStart('~').EnsureEndsWith("/"))
                .SelectMany(x => new[] { x + "{2}/Views/{1}/{0}", x + "{2}/Views/Shared/{0}" })
                .ToArray();
            _enableLocalizedViews = enableLocalizedViews;
        }

        public void PopulateValues(ViewLocationExpanderContext context)
        {
            var actionContext = context.ActionContext;
            var services = actionContext.HttpContext.RequestServices;

            // The theme, the device and the language come from the database. Before install only the app's views are searched.
            var installed = DataSettings.DatabaseIsInstalled();

            var theme = installed ? services.GetService<IThemeContext>()?.CurrentTheme : null;
            if (theme != null)
            {
                context.Values[ThemeKey] = theme.ThemeName;
            }

            if (context.AreaName.HasValue())
            {
                // AdminThemedAttribute sets the data token. Admin AJAX requests do not run it, but search the admin views too.
                var isAdminThemed = actionContext.RouteData.DataTokens.ContainsKey(AdminThemedAttribute.ExtraAreaViewLocationsKey)
                    || (context.AreaName.IsCaseInsensitiveEqual("admin") && actionContext.HttpContext.Request.IsAjaxRequest());

                if (isAdminThemed)
                {
                    context.Values[AdminKey] = "true";
                }
            }

            if (!installed)
            {
                return;
            }

            if (services.GetService<IMobileDeviceHelper>()?.IsMobileDevice() == true)
            {
                context.Values[MobileKey] = "true";
            }

            if (_enableLocalizedViews)
            {
                context.Values[LanguageKey] = services.GetService<IWorkContext>()?.WorkingLanguage?.UniqueSeoCode.NullEmpty() ?? "en";
            }
        }

        public IEnumerable<string> ExpandViewLocations(ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
        {
            var formats = _locationFormats.AsEnumerable();

            if (context.AreaName.HasValue())
            {
                var areaFormats = _areaLocationFormats.AsEnumerable();

                if (context.Values.ContainsKey(AdminKey))
                {
                    // The admin area cannot fall back to itself: its views come first. Other areas (plugins) fall back to them.
                    areaFormats = context.AreaName.IsCaseInsensitiveEqual("admin")
                        ? AdminThemedAttribute.ExtraAreaViewLocations.Concat(areaFormats)
                        : areaFormats.Concat(AdminThemedAttribute.ExtraAreaViewLocations);
                }

                formats = areaFormats.Concat(formats);
            }

            var themes = GetThemeChain(context);
            var lang = context.Values.TryGetValue(LanguageKey, out var l) ? l : null;
            var isMobile = context.Values.ContainsKey(MobileKey);

            // Main views and layouts were also searched in a "Layouts" subfolder, partials in a "Partials" subfolder.
            // ASP.NET Core finds layouts and partials alike (not as main page), so those search both.
            var subfolders = context.IsMainPage ? new[] { "Layouts" } : new[] { "Partials", "Layouts" };

            foreach (var format in formats)
            {
                var themedFormats = format.Contains(ThemeToken)
                    ? themes.Select(x => format.Replace(ThemeToken, x))
                    : new[] { format };

                foreach (var themedFormat in themedFormats)
                {
                    foreach (var path in subfolders.Select(x => themedFormat.Replace("{0}", x + "/{0}")).Append(themedFormat))
                    {
                        // The former display modes: mobile first (on mobile devices), each in the working language first.
                        if (isMobile)
                        {
                            if (lang != null)
                            {
                                yield return path + ".Mobile." + lang + ".cshtml";
                            }

                            yield return path + ".Mobile.cshtml";
                        }

                        if (lang != null)
                        {
                            yield return path + "." + lang + ".cshtml";
                        }

                        yield return path + ".cshtml";
                    }
                }
            }
        }

        private static IList<string> GetThemeChain(ViewLocationExpanderContext context)
        {
            var result = new List<string>();

            if (!context.Values.TryGetValue(ThemeKey, out var themeName))
            {
                return result;
            }

            var registry = context.ActionContext.HttpContext.RequestServices.GetService<IThemeRegistry>();
            var theme = registry?.GetThemeManifest(themeName);

            if (theme == null)
            {
                result.Add(themeName);
            }

            while (theme != null)
            {
                result.Add(theme.ThemeName);
                theme = theme.BaseTheme;
            }

            return result;
        }
    }
}
