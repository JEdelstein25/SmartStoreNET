using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Localization;

namespace SmartStore.Web.Framework.UI
{
    public static class LayoutExtensions
    {
        private static IPageAssetsBuilder GetPageAssetsBuilder(IHtmlHelper html)
        {
            return html.ViewContext.HttpContext.RequestServices.GetRequiredService<IPageAssetsBuilder>();
        }

        #region TitleParts

        public static void AddTitleParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddTitleParts(parts);
        }

        public static void AppendTitleParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendTitleParts(parts);
        }

        public static IHtmlContent SmartTitle(this IHtmlHelper html, bool addDefaultTitle, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            html.AppendTitleParts(parts);
            return new HtmlString(pageAssetsBuilder.GenerateTitle(addDefaultTitle));
        }

        #endregion

        #region MetaDescriptionParts

        public static void AddMetaDescriptionParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddMetaDescriptionParts(parts);
        }

        public static void AppendMetaDescriptionParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendMetaDescriptionParts(parts);
        }

        public static IHtmlContent SmartMetaDescription(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            html.AppendMetaDescriptionParts(parts);
            return new HtmlString(pageAssetsBuilder.GenerateMetaDescription().AttributeEncode());
        }

        #endregion

        #region MetaKeywordParts

        public static void AddMetaKeywordParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddMetaKeywordParts(parts);
        }

        public static void AppendMetaKeywordParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendMetaKeywordParts(parts);
        }

        public static IHtmlContent SmartMetaKeywords(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            html.AppendMetaKeywordParts(parts);
            return new HtmlString(pageAssetsBuilder.GenerateMetaKeywords().AttributeEncode());
        }

        #endregion

        #region MetaMisc

        public static IHtmlContent SmartMetaRobots(this IHtmlHelper html)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            return new HtmlString(pageAssetsBuilder.GenerateMetaRobots());
        }

        #endregion

        #region ScriptParts

        public static void AddScriptParts(this IHtmlHelper html, params string[] parts)
        {
            AddScriptParts(html, ResourceLocation.Foot, false, parts);
        }

        public static void AddScriptParts(this IHtmlHelper html, ResourceLocation location, params string[] parts)
        {
            AddScriptParts(html, location, false, parts);
        }

        public static void AddScriptParts(this IHtmlHelper html, bool excludeFromBundling, params string[] parts)
        {
            AddScriptParts(html, ResourceLocation.Foot, excludeFromBundling, parts);
        }

        public static void AddScriptParts(this IHtmlHelper html, ResourceLocation location, bool excludeFromBundling, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddScriptParts(location, excludeFromBundling, parts);
        }

        public static void AppendScriptParts(this IHtmlHelper html, params string[] parts)
        {
            AppendScriptParts(html, ResourceLocation.Foot, false, parts);
        }

        public static void AppendScriptParts(this IHtmlHelper html, ResourceLocation location, params string[] parts)
        {
            AppendScriptParts(html, location, false, parts);
        }

        public static void AppendScriptParts(this IHtmlHelper html, bool excludeFromBundling, params string[] parts)
        {
            AppendScriptParts(html, ResourceLocation.Foot, excludeFromBundling, parts);
        }

        public static void AppendScriptParts(this IHtmlHelper html, ResourceLocation location, bool excludeFromBundling, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendScriptParts(location, excludeFromBundling, parts);
        }

        public static IHtmlContent SmartScripts(this IHtmlHelper html, IUrlHelper urlHelper, ResourceLocation location, bool? enableBundling = null)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            return new HtmlString(pageAssetsBuilder.GenerateScripts(urlHelper, location, enableBundling));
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
        /// <returns></returns>
        public static IHtmlContent LocalizationScript(this IHtmlHelper html, string culture, string virtualPath, string pattern, string fallbackCulture = "en")
        {
            var fileResolver = html.ViewContext.HttpContext.RequestServices.GetRequiredService<ILocalizationFileResolver>();
            var result = fileResolver.Resolve(culture, virtualPath, pattern, true, fallbackCulture);

            if (result != null)
            {
                return new HtmlString("<script src='{0}' charset='UTF-8'></script>".FormatInvariant(result.VirtualPath));
            }
            else
            {
                return HtmlString.Empty;
            }
        }

        #endregion

        #region CssFileParts

        public static void AddCssFileParts(this IHtmlHelper html, params string[] parts)
        {
            AddCssFileParts(html, ResourceLocation.Head, false, parts);
        }

        public static void AddCssFileParts(this IHtmlHelper html, ResourceLocation location, params string[] parts)
        {
            AddCssFileParts(html, location, false, parts);
        }

        public static void AddCssFileParts(this IHtmlHelper html, bool excludeFromBundling, params string[] parts)
        {
            AddCssFileParts(html, ResourceLocation.Head, excludeFromBundling, parts);
        }

        public static void AddCssFileParts(this IHtmlHelper html, ResourceLocation location, bool excludeFromBundling, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddCssFileParts(location, excludeFromBundling, parts);
        }

        public static void AppendCssFileParts(this IHtmlHelper html, params string[] parts)
        {
            AppendCssFileParts(html, ResourceLocation.Head, false, parts);
        }

        public static void AppendCssFileParts(this IHtmlHelper html, ResourceLocation location, params string[] parts)
        {
            AppendCssFileParts(html, location, false, parts);
        }

        public static void AppendCssFileParts(this IHtmlHelper html, bool excludeFromBundling, params string[] parts)
        {
            AppendCssFileParts(html, ResourceLocation.Head, excludeFromBundling, parts);
        }

        public static void AppendCssFileParts(this IHtmlHelper html, ResourceLocation location, bool excludeFromBundling, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendCssFileParts(location, excludeFromBundling, parts);
        }

        public static IHtmlContent SmartCssFiles(this IHtmlHelper html, IUrlHelper urlHelper, ResourceLocation location, bool? enableBundling = null)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            return new HtmlString(pageAssetsBuilder.GenerateCssFiles(urlHelper, location, enableBundling));
        }

        #endregion

        #region CustomHeadParts

        public static void AddCustomHeadParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddCustomHeadParts(parts);
        }

        public static void AppendCustomHeadParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendCustomHeadParts(parts);
        }

        public static IHtmlContent CustomHead(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            html.AppendCustomHeadParts(parts);
            return new HtmlString(pageAssetsBuilder.GenerateCustomHead());
        }

        #endregion

        #region CanonicalUrlParts

        public static void AddCanonicalUrlParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddCanonicalUrlParts(parts);
        }

        public static void AppendCanonicalUrlParts(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AppendCanonicalUrlParts(parts);
        }

        public static IHtmlContent CanonicalUrls(this IHtmlHelper html, params string[] parts)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            html.AppendCanonicalUrlParts(parts);
            return new HtmlString(pageAssetsBuilder.GenerateCanonicalUrls());
        }

        #endregion

        #region LinkParts

        public static void AddLinkPart(this IHtmlHelper html, string rel, string href, string type = null, string media = null, string sizes = null, string hreflang = null)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddLinkPart(rel, href, type, media, sizes, hreflang);
        }

        public static void AddLinkPart(this IHtmlHelper html, string rel, string href, object htmlAttributes)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddLinkPart(rel, href, htmlAttributes);
        }

        public static void AddLinkPart(this IHtmlHelper html, string rel, string href, RouteValueDictionary htmlAttributes)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddLinkPart(rel, href, htmlAttributes);
        }

        public static IHtmlContent LinkRels(this IHtmlHelper html)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            return new HtmlString(pageAssetsBuilder.GenerateLinkRels());
        }

        #endregion

        #region Body

        public static void AddBodyAttribute(this IHtmlHelper html, string name, object value)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddBodyAttribute(name, value);
        }

        public static void AddBodyCssClass(this IHtmlHelper html, string cssClassName)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.AddBodyCssClass(cssClassName);
        }

        public static IHtmlContent BodyAttributes(this IHtmlHelper html)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            return html.Attrs(pageAssetsBuilder.BodyAttributes);
        }

        public static void SetHtmlId(this IHtmlHelper html, string htmlId)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            pageAssetsBuilder.SetHtmlId(htmlId);
        }

        public static IHtmlContent HtmlId(this IHtmlHelper html)
        {
            var pageAssetsBuilder = GetPageAssetsBuilder(html);
            var result = pageAssetsBuilder.GenerateHtmlId();

            try
            {
                result = result.ToAttribute("id");
            }
            catch { }

            return new HtmlString(result);
        }

        #endregion
    }
}
