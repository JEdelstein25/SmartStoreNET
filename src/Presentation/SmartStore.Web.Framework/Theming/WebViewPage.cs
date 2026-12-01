using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Themes;
using SmartStore.Services;
using SmartStore.Services.Cms;

namespace SmartStore.Web.Framework.Theming
{
    /// <summary>
    /// The base page of the app's, themes' and plugins' views: <c>@inherits SmartStore.Web.Framework.Theming.WebViewPage&lt;TModel&gt;</c>
    /// in a <c>_ViewImports.cshtml</c>.
    /// </summary>
    public abstract class WebViewPage<TModel> : RazorPage<TModel>
    {
        private WebViewPageHelper _helperInstance;

        private WebViewPageHelper _helper
        {
            get
            {
                if (_helperInstance == null)
                {
                    // One helper per request (lifetime scope), initialized with the first view that renders.
                    _helperInstance = ViewContext.HttpContext.RequestServices.GetRequiredService<WebViewPageHelper>();
                    _helperInstance.Initialize(ViewContext);
                }

                return _helperInstance;
            }
        }

        protected string CurrentPageType => _helper.CurrentPageType;

        protected object CurrentPageId => _helper.CurrentPageId;

        protected int CurrentCategoryId => _helper.CurrentPageType == "category" ? _helper.CurrentPageId.Convert<int>() : 0;

        protected int CurrentManufacturerId => _helper.CurrentPageType == "manufacturer" ? _helper.CurrentPageId.Convert<int>() : 0;

        protected int CurrentProductId => _helper.CurrentPageType == "product" ? _helper.CurrentPageId.Convert<int>() : 0;

        protected int CurrentTopicId => _helper.CurrentPageType == "topic" ? _helper.CurrentPageId.Convert<int>() : 0;

        protected bool IsHomePage => _helper.IsHomePage;

        protected bool IsMobileDevice => _helper.IsMobileDevice;

        protected bool IsStoreClosed => _helper.IsStoreClosed;

        public bool EnableHoneypotProtection => _helper.EnableHoneypotProtection;

        public string FileManagerUrl => _helper.FileManagerUrl;

        protected bool HasMessages => _helper.ResolveNotifications(null).Any();

        protected ICollection<LocalizedString> GetMessages(NotifyType type)
        {
            return _helper.ResolveNotifications(type).AsReadOnly();
        }

        /// <summary>
        /// Get a localized resource
        /// </summary>
        public Localizer T => _helper.T;

        /// <summary>
        /// Writes <c>@T("...")</c> unencoded, as MVC 5 wrote the former IHtmlString: localized resources may contain markup.
        /// Without this overload, C# binds <c>Write(T(...))</c> to <c>Write(string)</c> through the implicit string conversion, which encodes.
        /// </summary>
        public void Write(LocalizedString value)
        {
            base.Write((object)value);
        }

        // C# drops base-class overloads when one declared here applies, and string converts implicitly to LocalizedString,
        // so without these @someString (and a dynamic @item) would bind to Write(LocalizedString) and go out unencoded.
        // They must be declared here (new, not override) to stay in overload resolution.

        public new void Write(string value)
        {
            base.Write(value);
        }

        public new void Write(object value)
        {
            base.Write(value);
        }

        public ICommonServices CommonServices => _helper.Services;

        public IWorkContext WorkContext => _helper.Services.WorkContext;

        public ILinkResolver LinkResolver => _helper.LinkResolver;

        public IHtmlContent RenderWrappedSection(string name, object wrapperHtmlAttributes)
        {
            if (!IsSectionDefined(name))
            {
                return HtmlString.Empty;
            }

            var tagBuilder = new TagBuilder("div");
            tagBuilder.MergeAttributes(HtmlHelper.AnonymousObjectToHtmlAttributes(wrapperHtmlAttributes));
            tagBuilder.InnerHtml.AppendHtml(RenderSection(name, false));

            return tagBuilder;
        }

        public IHtmlContent RenderSection(string sectionName, Func<object, IHtmlContent> defaultContent)
        {
            return IsSectionDefined(sectionName) ? RenderSection(sectionName) : defaultContent(new object());
        }

        // The former Layout override resolved "_Layout" through the theme-aware view engine.
        // ASP.NET Core's view engine finds a layout name through ThemeViewLocationExpander itself.

        /// <summary>
        /// Replaces MVC 5's <c>@helper</c>: wraps a method of the view that writes markup (declared in <c>@functions</c>)
        /// as content that renders the method when it is written, e.g. <c>tab.Content(Helper(TabInfo))</c>.
        /// Unlike a Razor template delegate (<c>@&lt;text&gt;...&lt;/text&gt;</c>) the method may contain templates itself,
        /// such as the ones Html.LocalizedEditor takes.
        /// </summary>
        public IHtmlContent Helper(Action render)
        {
            Guard.NotNull(render, nameof(render));

            return Helper(() =>
            {
                render();
                return Task.CompletedTask;
            });
        }

        /// <inheritdoc cref="Helper(Action)"/>
        public IHtmlContent Helper(Func<Task> render)
        {
            Guard.NotNull(render, nameof(render));

            return new HelperResult(async writer =>
            {
                // The method's markup writes to the page's current writer.
                PushWriter(writer);
                try
                {
                    await render();
                }
                finally
                {
                    PopWriter();
                }
            });
        }

        /// <summary>
        /// Gets the manifest of the current active theme
        /// </summary>
        protected ThemeManifest ThemeManifest => _helper.ThemeContext?.CurrentTheme;

        /// <summary>
        /// Gets the current theme name. Override this in configuration views.
        /// </summary>
		[Obsolete("The theme name gets resolved automatically now. No need to override anymore.")]
        protected virtual string ThemeName => _helper.ThemeContext?.WorkingThemeName;

        public string GetThemeVariable(string varname, string defaultValue = "")
        {
            return GetThemeVariable<string>(varname, defaultValue);
        }

        /// <summary>
        /// Gets a runtime theme variable value
        /// </summary>
        /// <param name="varName">The name of the variable</param>
        /// <param name="defaultValue">The default value to return if the variable does not exist</param>
        /// <returns>The theme variable value</returns>
        public T GetThemeVariable<T>(string varName, T defaultValue = default(T))
        {
            Guard.NotEmpty(varName, "varName");

            var vars = this.ThemeVariables as IDictionary<string, object>;
            if (vars != null && vars.ContainsKey(varName))
            {
                string value = vars[varName] as string;
                if (!value.HasValue())
                {
                    return defaultValue;
                }
                return value.Convert<T>();
            }

            return defaultValue;
        }

        /// <summary>
        /// Gets the runtime theme variables as specified in the theme's config file
        /// alongside the merged user-defined variables
        /// </summary>
        public dynamic ThemeVariables => _helper.ThemeVariables;

        /// <summary>
        /// Modifies a URL (appends/updates a query string part and optionally removes another query string).
        /// </summary>
        /// <param name="url">The URL to modifiy. If <c>null</c>, the current page's URL is resolved.</param>
        /// <param name="query">The new query string part.</param>
        /// <param name="removeQueryName">A query string name to remove.</param>
        /// <returns>The modified URL.</returns>
        public string ModifyUrl(string url, string query, string removeQueryName = null)
        {
            var webHelper = _helper.Services?.WebHelper;
            if (webHelper == null)
            {
                return url;
            }

            url = url.NullEmpty() ?? webHelper.GetThisPageUrl(true);
            var url2 = webHelper.ModifyQueryString(url, query, null);

            if (removeQueryName.HasValue())
            {
                url2 = webHelper.RemoveQueryString(url2, removeQueryName);
            }

            return url2;
        }

        public string GenerateHelpUrl(HelpTopic topic)
        {
            var seoCode = WorkContext?.WorkingLanguage?.UniqueSeoCode;
            if (seoCode.IsEmpty())
            {
                return topic?.EnPath;
            }

            return SmartStoreVersion.GenerateHelpUrl(seoCode, topic);
        }

        public string GenerateHelpUrl(string path)
        {
            var seoCode = WorkContext?.WorkingLanguage?.UniqueSeoCode;
            if (seoCode.IsEmpty())
            {
                return path;
            }

            return SmartStoreVersion.GenerateHelpUrl(seoCode, path);
        }

        /// <summary>
        /// Tries to find a matching localization file for a given culture in the following order 
        /// (assuming <paramref name="culture"/> is 'de-DE', <paramref name="pattern"/> is 'lang-*.js' and <paramref name="fallbackCulture"/> is 'en-US'):
        /// <list type="number">
        ///		<item>Exact match > lang-de-DE.js</item>
        ///		<item>Neutral culture > lang-de.js</item>
        ///		<item>Any region for language > lang-de-CH.js</item>
        ///		<item>Exact match for fallback culture > lang-en-US.js</item>
        ///		<item>Neutral fallback culture > lang-en.js</item>
        ///		<item>Any region for fallback language > lang-en-GB.js</item>
        /// </list>
        /// </summary>
        /// <param name="culture">The ISO culture code to get a localization file for, e.g. 'de-DE'</param>
        /// <param name="virtualPath">The virtual path to search in</param>
        /// <param name="pattern">The pattern to match, e.g. 'lang-*.js'. The wildcard char MUST exist.</param>
        /// <param name="fallbackCulture">Optional.</param>
        /// <returns>Result</returns>
        public LocalizationFileResolveResult ResolveLocalizationFile(
            string culture,
            string virtualPath,
            string pattern,
            string fallbackCulture = "en")
        {
            return _helper.LocalizationFileResolver.Resolve(culture, virtualPath, pattern, true, fallbackCulture);
        }

        public bool HasMetadata(string name)
        {
            return TryGetMetadata<object>(name, out _);
        }

        /// <summary>
        /// Looks up an entry in ViewData dictionary first, then in ViewData.ModelMetadata.AdditionalValues dictionary
        /// </summary>
        /// <typeparam name="T">Actual type of value</typeparam>
        /// <param name="name">Name of entry</param>
        /// <returns>Result</returns>
        public T GetMetadata<T>(string name)
        {
            TryGetMetadata<T>(name, out var value);
            return value;
        }

        /// <summary>
        /// Looks up an entry in ViewData dictionary first, then in ViewData.ModelMetadata.AdditionalValues dictionary
        /// </summary>
        /// <typeparam name="T">Actual type of value</typeparam>
        /// <param name="name">Name of entry</param>
        /// <param name="defaultValue">The default value to return if item does not exist.</param>
        /// <returns>Result</returns>
        public T GetMetadata<T>(string name, T defaultValue)
        {
            if (TryGetMetadata<T>(name, out var value))
            {
                return value;
            }

            return defaultValue;
        }

        /// <summary>
        /// Looks up an entry in ViewData dictionary first, then in ViewData.ModelMetadata.AdditionalValues dictionary
        /// </summary>
        /// <typeparam name="T">Actual type of value</typeparam>
        /// <param name="name">Name of entry</param>
        /// <returns><c>true</c> if the entry exists in any of the dictionaries, <c>false</c> otherwise</returns>
        public bool TryGetMetadata<T>(string name, out T value)
        {
            value = default(T);

            var exists = ViewData.TryGetValue(name, out var raw);
            if (!exists)
            {
                exists = ViewData.ModelMetadata?.AdditionalValues?.TryGetValue(name, out raw) == true;
            }

            if (raw != null)
            {
                value = raw.Convert<T>();
            }

            return exists;
        }
    }

    public abstract class WebViewPage : WebViewPage<dynamic>
    {
    }
}