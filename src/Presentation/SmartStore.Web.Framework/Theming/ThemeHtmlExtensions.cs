using System.IO;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Themes;
using SmartStore.Services.Localization;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Theming
{
    public static class ThemeHtmlExtensions
    {

        #region ThemeVars

        public static IHtmlContent ThemeVarLabel(this IHtmlHelper html, ThemeVariableInfo info, string hint = null)
        {
            Guard.NotNull(info, "info");

            var result = new StringBuilder();
            var resKey = "ThemeVar.{0}.{1}".FormatInvariant(info.Manifest.ThemeName, info.Name);
            var services = html.ViewContext.HttpContext.RequestServices;
            var langId = services.GetRequiredService<IWorkContext>().WorkingLanguage.Id;
            var locService = services.GetRequiredService<ILocalizationService>();

            var displayName = locService.GetResource(resKey, langId, false, "", true);

            if (displayName.HasValue() && hint.IsEmpty())
            {
                hint = locService.GetResource(resKey + ".Hint", langId, false, "", true);
                hint = "${0}{1}".FormatInvariant(info.Name, hint.HasValue() ? "\n" + hint : "");
            }

            result.Append("<div class='ctl-label'>");
            result.Append(html.Label(html.NameForThemeVar(info), displayName.NullEmpty() ?? "$" + info.Name, new { @class = "x-col-form-label" }).ToHtmlString());
            if (hint.HasValue())
            {
                result.Append(html.Hint(hint).ToHtmlString());
            }
            result.Append("</div>");

            return new HtmlString(result.ToString());
        }

        public static IHtmlContent ThemeVarEditor(this IHtmlHelper html, ThemeVariableInfo info, object value)
        {
            Guard.NotNull(info, "info");

            string expression = html.NameForThemeVar(info);

            var strValue = string.Empty;

            var arrValue = value as string[];
            if (arrValue != null)
            {
                strValue = arrValue.Length > 0 ? arrValue[0] : value.ToString();
            }
            else
            {
                strValue = value.ToString();
            }

            var isDefault = strValue.IsCaseInsensitiveEqual(info.DefaultValue);
            var isValidColor = info.Type == ThemeVariableType.Color
                && ((strValue.HasValue() && ThemeVarsRepository.IsValidColor(strValue)) || (strValue.IsEmpty() && ThemeVarsRepository.IsValidColor(info.DefaultValue)));

            IHtmlContent control;

            if (isValidColor)
            {
                control = html.ColorBox(expression, strValue, info.DefaultValue);
            }
            else if (info.Type == ThemeVariableType.Boolean)
            {
                var locService = html.ViewContext.HttpContext.RequestServices.GetRequiredService<ILocalizationService>();
                control = html.CheckBox(expression, strValue.ToBool());
                var custom = "<label class='switch'>{0}<span class='switch-toggle' data-on='{1}' data-off='{2}'></span></label>".FormatInvariant(
                    control.ToHtmlString(),
                    locService.GetResource("Common.On").Truncate(3),
                    locService.GetResource("Common.Off").Truncate(3));

                control = new HtmlString(custom);
            }
            else if (info.Type == ThemeVariableType.Select)
            {
                control = ThemeVarSelectEditor(html, info, expression, strValue);
            }
            else
            {
                control = html.TextBox(expression, isDefault ? "" : strValue, new { placeholder = info.DefaultValue, @class = "form-control" });
            }

            return control;
        }

        public static IHtmlContent ThemeVarChainInfo(this IHtmlHelper html, ThemeVariableInfo info)
        {
            Guard.NotNull(info, "info");

            var currentTheme = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IThemeContext>().CurrentTheme;

            if (currentTheme != info.Manifest)
            {
                // the variable is inherited from a base theme: display an info badge
                var chainInfo = "<span class='themevar-chain-info'><i class='fa fa-chain fa-flip-horizontal'></i><span class='pl-1'>{0}</span></span>".FormatCurrent(info.Manifest.ThemeName);
                return new HtmlString(chainInfo);
            }

            return HtmlString.Empty;
        }

        private static IHtmlContent ThemeVarSelectEditor(IHtmlHelper html, ThemeVariableInfo info, string expression, string value)
        {
            var manifest = info.Manifest;

            if (!manifest.Selects.ContainsKey(info.SelectRef))
            {
                throw new SmartException("A select list with id '{0}' was not specified. Please specify a 'Select' element with at least one 'Option' child.", info.SelectRef);
            }

            //var isDefault = value.IsCaseInsensitiveEqual(info.DefaultValue);

            var selectList = from x in manifest.Selects[info.SelectRef]
                             select new SelectListItem
                             {
                                 Value = x,
                                 Text = x, // TODO: (mc) Localize
                                 Selected = x.IsCaseInsensitiveEqual(value)
                             };

            return html.DropDownList(expression, selectList, new { placeholder = info.DefaultValue, @class = "form-control" });
        }

        public static string NameForThemeVar(this IHtmlHelper html, ThemeVariableInfo info)
        {
            return "values[{0}]".FormatInvariant(info.Name);
        }

        public static string IdForThemeVar(this IHtmlHelper html, ThemeVariableInfo info)
        {
            return TagBuilder.CreateSanitizedId(html.NameForThemeVar(info), "_");
        }

        #endregion


        #region Href & Path

        public static string ThemeAwareContent(this IUrlHelper url, string path)
        {
            var themeContext = url.ActionContext.HttpContext.RequestServices.GetRequiredService<IThemeContext>();
            var currentTheme = themeContext.CurrentTheme;
            if (currentTheme == null)
            {
                return string.Empty;
            }

            return url.ThemeAwareContent(currentTheme, path);
        }

        public static string ThemeAwareContent(this IUrlHelper url, ThemeManifest manifest, string path)
        {
            path = EnsurePath(path);

            string fullPath = Path.Combine(manifest.Path, path);
            if (File.Exists(fullPath))
            {
                return url.Content(manifest.Location + "/" + Path.Combine(manifest.ThemeName, path));
            }

            fullPath = CommonHelper.MapPath("~/" + path);
            if (File.Exists(fullPath))
            {
                return url.Content("~/" + path);
            }

            return string.Empty;
        }

        public static string ThemePath(this IHtmlHelper html, string path)
        {
            var themeContext = html.ViewContext.HttpContext.RequestServices.GetRequiredService<IThemeContext>();
            var currentTheme = themeContext.CurrentTheme;
            if (currentTheme == null)
            {
                return string.Empty;
            }

            return html.ThemePath(currentTheme, path);
        }

        public static string ThemePath(this IHtmlHelper html, ThemeManifest manifest, string path)
        {
            path = EnsurePath(path);
            return "{0}{1}/{2}".FormatCurrent(manifest.Location, manifest.ThemeName, path);
        }

        private static string EnsurePath(string path)
        {
            if (path.StartsWith("/"))
            {
                return path.Substring(1);
            }

            if (path.StartsWith("~/"))
            {
                return path.Substring(2);
            }

            return path;
        }

        #endregion

    }

}
