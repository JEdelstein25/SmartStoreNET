using System.Linq;
using Microsoft.AspNetCore.Http;
using SmartStore.Core;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Themes;
using SmartStore.Core.Themes;
using SmartStore.Services.Common;

namespace SmartStore.Web.Framework.Theming
{
    public partial class ThemeContext : IThemeContext
    {
        internal const string OverriddenThemeNameKey = "OverriddenThemeName";

        private readonly IWorkContext _workContext;
        private readonly IStoreContext _storeContext;
        private readonly IGenericAttributeService _genericAttributeService;
        private readonly ThemeSettings _themeSettings;
        private readonly IThemeRegistry _themeRegistry;
        private readonly IHttpContextAccessor _httpContextAccessor;

        private bool _themeIsCached;
        private string _cachedThemeName;

        private ThemeManifest _currentTheme;

        public ThemeContext(
            IWorkContext workContext,
            IStoreContext storeContext,
            IGenericAttributeService genericAttributeService,
            ThemeSettings themeSettings,
            IThemeRegistry themeRegistry,
            IHttpContextAccessor httpContextAccessor)
        {
            _workContext = workContext;
            _storeContext = storeContext;
            _genericAttributeService = genericAttributeService;
            _themeSettings = themeSettings;
            _themeRegistry = themeRegistry;
            _httpContextAccessor = httpContextAccessor;
        }

        private HttpContext HttpContext => _httpContextAccessor.HttpContext;

        public string WorkingThemeName
        {
            get
            {
                if (_themeIsCached)
                {
                    return _cachedThemeName;
                }

                var customer = _workContext.CurrentCustomer;
                bool isUserSpecific = false;
                string theme = "";
                if (_themeSettings.AllowCustomerToSelectTheme)
                {
                    if (_themeSettings.SaveThemeChoiceInCookie)
                    {
                        theme = HttpContext.GetUserThemeChoiceFromCookie();
                    }
                    else
                    {
                        if (customer != null)
                        {
                            theme = customer.GetAttribute<string>(SystemCustomerAttributeNames.WorkingThemeName, _genericAttributeService, _storeContext.CurrentStore.Id);
                        }
                    }

                    isUserSpecific = theme.HasValue();
                }

                // default store theme
                if (string.IsNullOrEmpty(theme))
                {
                    theme = _themeSettings.DefaultTheme;
                }

                // ensure that theme exists
                if (!_themeRegistry.ThemeManifestExists(theme))
                {
                    var manifest = _themeRegistry.GetThemeManifests().FirstOrDefault();
                    if (manifest == null)
                    {
                        // no active theme in system. Throw!
                        throw Error.Application("At least one theme must be in active state, but the theme registry does not contain a valid theme package.");
                    }
                    theme = manifest.ThemeName;
                    if (isUserSpecific)
                    {
                        // the customer chosen theme does not exists (anymore). Invalidate it!
                        HttpContext.SetUserThemeChoiceInCookie(null);
                        if (customer != null)
                        {
                            _genericAttributeService.SaveAttribute(customer, SystemCustomerAttributeNames.WorkingThemeName, string.Empty, _storeContext.CurrentStore.Id);
                        }
                    }
                }

                // cache theme
                _cachedThemeName = theme;
                _themeIsCached = true;
                return theme;
            }
            set
            {
                if (!_themeSettings.AllowCustomerToSelectTheme)
                    return;

                if (value.HasValue() && !_themeRegistry.ThemeManifestExists(value))
                    return;

                HttpContext.SetUserThemeChoiceInCookie(value.NullEmpty());

                if (_workContext.CurrentCustomer != null)
                {
                    _genericAttributeService.SaveAttribute(_workContext.CurrentCustomer, SystemCustomerAttributeNames.WorkingThemeName, value.EmptyNull(), _storeContext.CurrentStore.Id);
                }

                // clear cache
                _themeIsCached = false;
            }
        }

        public void SetRequestTheme(string theme)
        {
            // The request override lived in the route data tokens; HttpContext.Items is its per-request place now.
            var items = HttpContext?.Items;
            if (items == null)
                return;

            if (theme.HasValue())
            {
                items[OverriddenThemeNameKey] = theme;
            }
            else
            {
                items.Remove(OverriddenThemeNameKey);
            }

            _currentTheme = null;
        }

        public string GetRequestTheme()
        {
            return HttpContext?.Items[OverriddenThemeNameKey] as string;
        }

        public void SetPreviewTheme(string theme)
        {
            HttpContext.SetPreviewModeValue(OverriddenThemeNameKey, theme);
            _currentTheme = null;
        }

        public string GetPreviewTheme()
        {
            return HttpContext.GetPreviewModeValue(OverriddenThemeNameKey);
        }

        public ThemeManifest CurrentTheme
        {
            get
            {
                if (_currentTheme == null)
                {
                    var themeOverride = GetRequestTheme() ?? GetPreviewTheme();
                    if (themeOverride != null)
                    {
                        // the theme to be used can be overwritten on request/session basis (e.g. for live preview, editing etc.)
                        _currentTheme = _themeRegistry.GetThemeManifest(themeOverride);
                    }
                    else
                    {
                        _currentTheme = _themeRegistry.GetThemeManifest(WorkingThemeName);
                    }
                }

                return _currentTheme;
            }
        }
    }
}
