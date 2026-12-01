using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text;
using System.Net;
using System.Text.Encodings.Web;
using System.Threading;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Localization;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Utilities;
using SmartStore.Utilities.ObjectPools;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.Settings;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework
{
    public enum InputEditorType
    {
        TextBox,
        Password,
        Hidden,
        Checkbox/*,
        RadioButton*/
    }

    public static class HtmlExtensions
    {
        private static T Resolve<T>(this IHtmlHelper helper)
        {
            return helper.ViewContext.HttpContext.RequestServices.GetRequiredService<T>();
        }

        private static ModelExpression GetModelExpression<TModel, TValue>(IHtmlHelper<TModel> helper, Expression<Func<TModel, TValue>> expression)
        {
            return helper.Resolve<ModelExpressionProvider>().CreateModelExpression(helper.ViewData, expression);
        }

        private static string GetExpressionText<TModel, TValue>(IHtmlHelper<TModel> helper, Expression<Func<TModel, TValue>> expression)
        {
            return helper.Resolve<ModelExpressionProvider>().GetExpressionText(expression);
        }

        public static IHtmlContent Hint(this IHtmlHelper helper, string value)
        {
            if (String.IsNullOrEmpty(value))
            {
                return HtmlString.Empty;
            }

            // create a
            var a = new TagBuilder("a");
            a.MergeAttribute("href", "#");
            a.MergeAttribute("onclick", "return false;");
            //a.MergeAttribute("rel", "tooltip");
            a.MergeAttribute("title", value);
            a.MergeAttribute("tabindex", "-1");
            a.AddCssClass("hint");

            // Create img
            var img = new TagBuilder("i");
            img.AddCssClass("fa fa-question-circle");

            a.InnerHtml.AppendHtml(img);

            // Render tag
            return a;
        }

        public static HelperResult LocalizedEditor<T, TLocalizedModelLocal>(this IHtmlHelper<T> helper, string name, Func<int, HelperResult> localizedTemplate, Func<T, HelperResult> standardTemplate)
            where T : ILocalizedModel<TLocalizedModelLocal>
            where TLocalizedModelLocal : ILocalizedModelLocal
        {
            return HtmlContentExtensions.CreateHelperResult(writer =>
            {
                if (helper.ViewData.Model.Locales.Count > 1)
                {
                    var languageService = helper.Resolve<ILanguageService>();

                    writer.Write("<div class='locale-editor'>");
                    var tabStrip = helper.SmartStore().TabStrip().Name(name).SmartTabSelection(false).Style(TabsStyle.Tabs).AddCssClass("nav-locales").Items(x =>
                    {
                        if (standardTemplate != null)
                        {
                            var masterLanguage = languageService.GetLanguageById(languageService.GetDefaultLanguageId());
                            x.Add().Text(helper.Resolve<ILocalizationService>().GetResource("Admin.Common.Standard"))
                                .ContentHtmlAttributes(new { @class = "locale-editor-content", data_lang = masterLanguage.LanguageCulture, data_rtl = masterLanguage.Rtl.ToString().ToLower() })
                                .Content(standardTemplate(helper.ViewData.Model))
                                .Selected(true);
                        }

                        for (int i = 0; i < helper.ViewData.Model.Locales.Count; i++)
                        {
                            var locale = helper.ViewData.Model.Locales[i];
                            var language = languageService.GetLanguageById(locale.LanguageId);

                            x.Add().Text(language.Name)
                               .LinkHtmlAttributes(new { title = language.Name })
                               .ContentHtmlAttributes(new { @class = "locale-editor-content", data_lang = language.LanguageCulture, data_rtl = language.Rtl.ToString().ToLower() })
                               .Content(localizedTemplate(i))
                               .ImageUrl("~/Content/images/flags/" + language.FlagImageFileName)
                               .Selected(i == 0 && standardTemplate == null);
                        }
                    }).ToHtmlString();
                    writer.Write(tabStrip);
                    writer.Write("</div>");
                }
                else if (standardTemplate != null)
                {
                    standardTemplate(helper.ViewData.Model).WriteTo(writer, HtmlEncoder.Default);
                }
            });
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent DeleteConfirmation<T>(this IHtmlHelper<T> helper, string buttonsSelector = null) where T : EntityModelBase
        {
            return DeleteConfirmation<T>(helper, "", buttonsSelector);
        }

        /// <summary>
        /// Adds an action name parameter for using other delete action names		
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="helper"></param>
        /// <param name="actionName"></param>
        /// <param name="buttonsSelector"></param>
        /// <returns></returns>
        public static IHtmlContent DeleteConfirmation<T>(this IHtmlHelper<T> helper, string actionName, string buttonsSelector = null) where T : EntityModelBase
        {
            if (String.IsNullOrEmpty(actionName))
                actionName = "Delete";

            var modalId = helper.ViewData.ModelMetadata.ModelType.Name.ToLower() + "-delete-confirmation";

            var deleteConfirmationModel = new DeleteConfirmationModel
            {
                Id = helper.ViewData.Model.Id,
                ControllerName = (string)helper.ViewContext.RouteData.Values["controller"],
                ActionName = actionName,
                ButtonSelector = buttonsSelector,
                // TODO: (MC) this is really awkward, but sufficient for the moment
                EntityType = buttonsSelector.Replace("-delete", "")
            };

            var script = string.Empty;
            if (buttonsSelector.HasValue())
            {
                script = "<script>$(function() { $('#" + modalId + "').modal(); $('#" + buttonsSelector + "').on('click', function(e){e.preventDefault();openModalWindow('" + modalId + "');} );  });</script>\n";
            }

            helper.SmartStore().Window().Name(modalId)
                .Title(helper.Resolve<ILocalizationService>().GetResource("Admin.Common.AreYouSure"))
                .AddCssClass("modal-confirm-delete")
                .BodyHtmlAttributes(new { @class = "pt-0" })
                .Content(helper.PartialAsync("Delete", deleteConfirmationModel).GetAwaiter().GetResult())
                .Show(false)
                .Render();

            return new HtmlString(script);
        }

        public static IHtmlContent SmartLabel(this IHtmlHelper helper, string expression, string labelText, string hint = null, object htmlAttributes = null)
        {
            var result = PooledStringBuilder.Rent();

            result.Append("<div class='ctl-label'>");

            if (expression.IsEmpty() && labelText.IsEmpty())
            {
                result.Append("<label>&nbsp;</label>");
            }
            else
            {
                var labelAttrs = new RouteValueDictionary(htmlAttributes);
                var label = helper.Label(expression, labelText, labelAttrs);

                result.Append(label.ToHtmlString());
            }

            if (hint.HasValue())
            {
                result.Append(helper.Hint(hint).ToHtmlString());
            }

            result.Append("</div>");

            return new HtmlString(result.ToStringAndReturn());
        }

        public static IHtmlContent SmartLabelFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            bool displayHint = true,
            object htmlAttributes = null)
        {
            var metadata = GetModelExpression(helper, expression).Metadata;
            metadata.AdditionalValues.TryGetValue("SmartResourceDisplayName", out object resourceDisplayName);

            return SmartLabelFor(helper, expression, resourceDisplayName as SmartResourceDisplayName, metadata, displayHint, htmlAttributes);
        }

        public static IHtmlContent SmartLabelFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            string resourceKey,
            bool displayHint = true,
            object htmlAttributes = null)
        {
            Guard.NotEmpty(resourceKey, nameof(resourceKey));

            var metadata = GetModelExpression(helper, expression).Metadata;
            var resourceDisplayName = new SmartResourceDisplayName(resourceKey, metadata.PropertyName);

            return SmartLabelFor(helper, expression, resourceDisplayName, metadata, displayHint, htmlAttributes);
        }

        private static IHtmlContent SmartLabelFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            SmartResourceDisplayName resourceDisplayName,
            Microsoft.AspNetCore.Mvc.ModelBinding.ModelMetadata metadata,
            bool displayHint = true,
            object htmlAttributes = null)
        {
            var result = PooledStringBuilder.Rent();
            string labelText = null;
            string hint = null;

            if (resourceDisplayName != null)
            {
                // resolve label display name
                labelText = resourceDisplayName.DisplayName.NullEmpty();
                if (labelText == null)
                {
                    // take reskey as absolute fallback
                    labelText = resourceDisplayName.ResourceKey;
                }

                // resolve hint
                if (displayHint)
                {
                    var langId = helper.Resolve<IWorkContext>().WorkingLanguage.Id;
                    hint = helper.Resolve<ILocalizationService>().GetResource(resourceDisplayName.ResourceKey + ".Hint", langId, false, "", true);
                }
            }

            if (labelText == null)
            {
                labelText = metadata.PropertyName.SplitPascalCase();
            }

            var labelAttrs = new RouteValueDictionary(htmlAttributes);
            //labelAttrs.AppendCssClass("col-form-label");

            var label = helper.LabelFor(expression, labelText, labelAttrs);

            if (displayHint)
            {
                result.Append("<div class='ctl-label'>");
                {
                    result.Append(label.ToHtmlString());
                    if (hint.HasValue())
                    {
                        result.Append(helper.Hint(hint).ToHtmlString());
                    }
                }
                result.Append("</div>");
            }
            else
            {
                result.Append(label.ToHtmlString());
            }

            return new HtmlString(result.ToStringAndReturn());
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string FieldNameFor<T, TResult>(this IHtmlHelper<T> html, Expression<Func<T, TResult>> expression)
        {
            return html.NameFor(expression);
        }

        public static string FieldIdFor<T, TResult>(this IHtmlHelper<T> html, Expression<Func<T, TResult>> expression)
        {
            return html.IdFor(expression);
        }

        /// <summary>
        /// Creates a days, months, years drop down list using an HTML select control. 
        /// The parameters represent the value of the "name" attribute on the select control.
        /// </summary>
        /// <param name="html">HTML helper</param>
        /// <param name="dayName">"Name" attribute of the day drop down list.</param>
        /// <param name="monthName">"Name" attribute of the month drop down list.</param>
        /// <param name="yearName">"Name" attribute of the year drop down list.</param>
        /// <param name="beginYear">Begin year</param>
        /// <param name="endYear">End year</param>
        /// <param name="selectedDay">Selected day</param>
        /// <param name="selectedMonth">Selected month</param>
        /// <param name="selectedYear">Selected year</param>
        /// <param name="localizeLabels">Localize labels</param>
        /// <returns></returns>
        public static IHtmlContent DatePickerDropDowns(this IHtmlHelper html,
            string dayName, string monthName, string yearName,
            int? beginYear = null, int? endYear = null,
            int? selectedDay = null, int? selectedMonth = null, int? selectedYear = null, bool localizeLabels = true, bool disabled = false)
        {
            var row = new TagBuilder("div");
            row.AddCssClass("row xs-gutters");

            var daysCol = new TagBuilder("div");
            daysCol.AddCssClass("col");

            var monthsCol = new TagBuilder("div");
            monthsCol.AddCssClass("col");

            var yearsCol = new TagBuilder("div");
            yearsCol.AddCssClass("col");

            var daysList = new TagBuilder("select");
            var monthsList = new TagBuilder("select");
            var yearsList = new TagBuilder("select");

            daysList.Attributes.Add("data-native-menu", "false");
            monthsList.Attributes.Add("data-native-menu", "false");
            yearsList.Attributes.Add("data-native-menu", "false");

            daysList.Attributes.Add("name", dayName);
            monthsList.Attributes.Add("name", monthName);
            yearsList.Attributes.Add("name", yearName);

            daysList.Attributes.Add("id", dayName);
            monthsList.Attributes.Add("id", monthName);
            yearsList.Attributes.Add("id", yearName);

            daysList.Attributes.Add("class", "date-part form-control noskin remember");
            monthsList.Attributes.Add("class", "date-part form-control noskin remember");
            yearsList.Attributes.Add("class", "date-part form-control noskin remember");

            daysList.Attributes.Add("data-minimum-results-for-search", "100");
            monthsList.Attributes.Add("data-minimum-results-for-search", "100");
            //yearsList.Attributes.Add("data-minimum-results-for-search", "100");

            if (disabled)
            {
                daysList.Attributes.Add("disabled", "disabled");
                monthsList.Attributes.Add("disabled", "disabled");
                yearsList.Attributes.Add("disabled", "disabled");
            }

            var days = new StringBuilder();
            var months = new StringBuilder();
            var years = new StringBuilder();

            string dayLocale, monthLocale, yearLocale;
            if (localizeLabels)
            {
                var locService = html.Resolve<ILocalizationService>();
                dayLocale = locService.GetResource("Common.Day");
                monthLocale = locService.GetResource("Common.Month");
                yearLocale = locService.GetResource("Common.Year");
            }
            else
            {
                dayLocale = "Day";
                monthLocale = "Month";
                yearLocale = "Year";
            }

            days.AppendFormat("<option value=''>{0}</option>", dayLocale);
            for (int i = 1; i <= 31; i++)
                days.AppendFormat("<option value='{0}'{1}>{0}</option>", i,
                    (selectedDay.HasValue && selectedDay.Value == i) ? " selected=\"selected\"" : null);


            months.AppendFormat("<option value=''>{0}</option>", monthLocale);
            for (int i = 1; i <= 12; i++)
            {
                months.AppendFormat("<option value='{0}'{1}>{2}</option>",
                                    i,
                                    (selectedMonth.HasValue && selectedMonth.Value == i) ? " selected=\"selected\"" : null,
                                    CultureInfo.CurrentUICulture.DateTimeFormat.GetMonthName(i));
            }


            years.AppendFormat("<option value=''>{0}</option>", yearLocale);

            if (beginYear == null)
                beginYear = DateTime.UtcNow.Year - 90;
            if (endYear == null)
                endYear = DateTime.UtcNow.Year + 10;

            for (int i = beginYear.Value; i <= endYear.Value; i++)
                years.AppendFormat("<option value='{0}'{1}>{0}</option>", i,
                    (selectedYear.HasValue && selectedYear.Value == i) ? " selected=\"selected\"" : null);

            daysList.InnerHtml.AppendHtml(days.ToString());
            monthsList.InnerHtml.AppendHtml(months.ToString());
            yearsList.InnerHtml.AppendHtml(years.ToString());

            daysCol.InnerHtml.AppendHtml(daysList);
            monthsCol.InnerHtml.AppendHtml(monthsList);
            yearsCol.InnerHtml.AppendHtml(yearsList);

            row.InnerHtml.AppendHtml(daysCol).AppendHtml(monthsCol).AppendHtml(yearsCol);

            return row;
        }

        #region DropDownList Extensions

        private static readonly SelectListItem[] _singleEmptyItem = new[] { new SelectListItem { Text = "", Value = "" } };

        public static IHtmlContent DropDownListForEnum<TModel, TEnum>(
            this IHtmlHelper<TModel> htmlHelper,
            Expression<Func<TModel, TEnum>> expression,
            string optionLabel = null) where TEnum : struct
        {
            return htmlHelper.DropDownListForEnum(expression, null, optionLabel);
        }

        public static IHtmlContent DropDownListForEnum<TModel, TEnum>(
            this IHtmlHelper<TModel> htmlHelper,
            Expression<Func<TModel, TEnum>> expression,
            object htmlAttributes,
            string optionLabel = null) where TEnum : struct
        {
            IDictionary<string, object> attrs = null;
            if (htmlAttributes != null)
            {
                attrs = CommonHelper.ObjectToDictionary(htmlAttributes);
            }

            return htmlHelper.DropDownListForEnum(expression, attrs, optionLabel);
        }

        public static IHtmlContent DropDownListForEnum<TModel, TEnum>(
            this IHtmlHelper<TModel> htmlHelper,
            Expression<Func<TModel, TEnum>> expression,
            IDictionary<string, object> htmlAttributes,
            string optionLabel = null) where TEnum : struct
        {
            if (!typeof(TEnum).IsEnum)
                throw new ArgumentException("An Enumeration type is required.", "expression");

            var localizationService = htmlHelper.Resolve<ILocalizationService>();
            var workContext = htmlHelper.Resolve<IWorkContext>();

            var modelExpression = GetModelExpression(htmlHelper, expression);
            var metadata = modelExpression.Metadata;
            Type enumType = metadata.ModelType.GetNonNullableType();
            IEnumerable<TEnum> values = Enum.GetValues(enumType).Cast<TEnum>();

            IEnumerable<SelectListItem> items =
                values.Select(value => new SelectListItem
                {
                    Text = value.GetLocalizedEnum(localizationService, workContext),
                    Value = Enum.GetName(enumType, value),
                    Selected = value.Equals(modelExpression.Model.Convert(enumType))
                });

            if (metadata.IsNullableValueType)
            {
                items = _singleEmptyItem.Concat(items);
            }

            return htmlHelper.DropDownListFor(expression, items, optionLabel, htmlAttributes);
        }

        #endregion

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent Widget(this IHtmlHelper helper, string widgetZone)
        {
            return helper.Widget(widgetZone, null);
        }

        public static IHtmlContent Widget(this IHtmlHelper helper, string widgetZone, object model)
        {
            var arguments = GetWidgetsByZoneArguments(helper, widgetZone, model);
            if (arguments != null)
            {
                // The "WidgetsByZone" view component replaces the WidgetController.WidgetsByZone child action (#157).
                return helper.ViewComponent("WidgetsByZone", arguments);
            }

            return HtmlString.Empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RenderWidget(this IHtmlHelper helper, string widgetZone)
        {
            helper.RenderWidget(widgetZone, null);
        }

        public static void RenderWidget(this IHtmlHelper helper, string widgetZone, object model)
        {
            helper.Widget(widgetZone, model).WriteTo(helper.ViewContext.Writer, HtmlEncoder.Default);
        }

        private static object GetWidgetsByZoneArguments(IHtmlHelper helper, string widgetZone, object model)
        {
            if (widgetZone.HasValue())
            {
                model = model ?? helper.ViewData.Model;
                var widgetSelector = helper.Resolve<IWidgetSelector>();
                var widgets = widgetSelector.GetWidgets(widgetZone, model).ToList();
                if (widgets.Any())
                {
                    var zoneModel = new WidgetZoneModel { Widgets = widgets, WidgetZone = widgetZone, Model = model };
                    return new { zoneModel = zoneModel, model = model };
                }
            }

            return null;
        }

        public static IHtmlContent MetaAcceptLanguage(this IHtmlHelper html)
        {
            var acceptLang = WebUtility.HtmlEncode(Thread.CurrentThread.CurrentUICulture.ToString());
            return new HtmlString(string.Format("<meta name=\"accept-language\" content=\"{0}\"/>", acceptLang));
        }

        public static IHtmlContent LanguageAttributes(this IHtmlHelper html, bool omitLTR = false)
        {
            return LanguageAttributes(html, html.Resolve<IWorkContext>().WorkingLanguage, omitLTR);
        }

        public static IHtmlContent LanguageAttributes<T>(this IHtmlHelper html, LocalizedValue<T> localizedValue)
        {
            if (localizedValue == null || !localizedValue.BidiOverride)
            {
                return HtmlString.Empty;
            }

            return LanguageAttributes(html, localizedValue.CurrentLanguage, false);
        }

        public static IHtmlContent LanguageAttributes(this IHtmlHelper html, Language currentLanguage, bool omitLTR = false)
        {
            Guard.NotNull(currentLanguage, nameof(currentLanguage));

            var code = currentLanguage.GetTwoLetterISOLanguageName();
            var rtl = currentLanguage.Rtl;

            var result = "lang=\"" + code + "\"";
            if (rtl || !omitLTR)
            {
                result += " dir=\"" + (rtl ? "rtl" : "ltr") + "\"";
            }

            return new HtmlString(result);
        }

        public static IHtmlContent LanguageAttributes(this IHtmlHelper html, bool currentRtl, Language pageLanguage)
        {
            Guard.NotNull(pageLanguage, nameof(pageLanguage));

            if (currentRtl == pageLanguage.Rtl)
            {
                return HtmlString.Empty;
            }

            var result = "dir=\"" + (currentRtl ? "rtl" : "ltr") + "\"";
            return new HtmlString(result);
        }

        public static IHtmlContent ControlGroupFor<TModel, TValue>(
            this IHtmlHelper<TModel> html,
            Expression<Func<TModel, TValue>> expression,
            InputEditorType editorType = InputEditorType.TextBox,
            bool required = false,
            string helpHint = null,
            string breakpoint = "md",
            string additionalCtrlClasses = "")
        {
            if (editorType == InputEditorType.Hidden)
            {
                return html.HiddenFor(expression);
            }

            string inputHtml = "";
            var htmlAttributes = new RouteValueDictionary();
            var modelExpression = GetModelExpression(html, expression);
            var metadata = modelExpression.Metadata;
            var dataTypeName = metadata.DataTypeName.EmptyNull();
            var groupClass = "form-group row";
            var labelClass = "col-{0}-3 col-form-label".FormatInvariant(breakpoint.NullEmpty() ?? "md");
            var controlsClass = "col-{0}-9".FormatInvariant(breakpoint.NullEmpty() ?? "md");
            var sb = new StringBuilder("<div class='{0}'>".FormatWith(groupClass));

            if (editorType != InputEditorType.Checkbox)
            {
                var className = labelClass + (required ? " required" : "");
                var fieldId = html.IdFor(expression);
                sb.AppendLine(html.LabelFor(expression, new { @class = className, @for = fieldId }).ToHtmlString());
            }

            sb.AppendLine("<div class='{0}'>".FormatWith(controlsClass));

            if (!required && (editorType == InputEditorType.TextBox || editorType == InputEditorType.Password))
            {
                htmlAttributes.Add("placeholder", html.Resolve<ILocalizationService>().GetResource("Common.Optional"));
            }

            switch (dataTypeName)
            {
                case "EmailAddress":
                    htmlAttributes.Add("type", "email");
                    break;
                case "PhoneNumber":
                    htmlAttributes.Add("type", "tel");
                    break;
            }

            htmlAttributes.Add("class", "form-control" + (additionalCtrlClasses.HasValue() ? " " + additionalCtrlClasses : ""));

            switch (editorType)
            {
                case InputEditorType.Checkbox:
                    CommonHelper.TryConvert<bool>(modelExpression.Model, out var isChecked);
                    inputHtml = string.Format("<div class='form-check'>{0}<label class='form-check-label' for='{1}'>{2}</label></div>",
                        html.CheckBox(GetExpressionText(html, expression), isChecked, new { @class = "form-check-input" }).ToHtmlString(),
                        html.IdFor(expression),
                        metadata.GetDisplayName());
                    break;
                case InputEditorType.Password:
                    inputHtml = html.PasswordFor(expression, htmlAttributes).ToHtmlString();
                    break;
                default:
                    inputHtml = html.TextBoxFor(expression, htmlAttributes).ToHtmlString();
                    break;
            }

            sb.AppendLine(inputHtml);
            sb.AppendLine(html.ValidationMessageFor(expression).ToHtmlString());
            if (helpHint.HasValue())
            {
                sb.AppendLine(string.Format("<div class='form-text text-muted'>{0}</div>", helpHint));
            }
            sb.AppendLine("</div>"); // div.controls

            sb.AppendLine("</div>"); // div.control-group

            return new HtmlString(sb.ToString());
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent ColorBox(this IHtmlHelper html, string name, string color)
        {
            return ColorBox(html, name, color, null);
        }

        public static IHtmlContent ColorBox(this IHtmlHelper html, string name, string color, string defaultColor)
        {
            var sb = PooledStringBuilder.Rent();

            defaultColor = defaultColor.EmptyNull();
            var isDefault = color.IsCaseInsensitiveEqual(defaultColor);

            sb.Append("<div class='input-group colorpicker-component sm-colorbox' data-fallback-color='{0}'>".FormatInvariant(defaultColor));

            sb.Append(html.TextBox(name, isDefault ? "" : color, new { @class = "form-control colorval", placeholder = defaultColor }).ToHtmlString());
            sb.AppendFormat("<div class='input-group-append input-group-addon'><div class='input-group-text'><i class='thecolor' style='{0}'>&nbsp;</i></div></div>", defaultColor.HasValue() ? "background-color: " + defaultColor : "");

            sb.Append("</div>");

            return new HtmlString(sb.ToStringAndReturn());
        }

        public static IHtmlContent TableFormattedVariantAttributes(this IHtmlHelper helper, string formattedVariantAttributes, string separatorLines = "<br />", string separatorValues = ": ")
        {
            var sb = new StringBuilder();
            string name, value;
            string[] lines = formattedVariantAttributes.SplitSafe(separatorLines);

            if (lines.Length <= 0)
                return HtmlString.Empty;

            sb.Append("<table class=\"product-attribute-table\">");

            foreach (string line in lines)
            {
                sb.Append("<tr>");
                if (line.SplitToPair(out name, out value, separatorValues))
                {
                    sb.AppendFormat("<td class=\"column-name\">{0}:</td>", name);
                    sb.AppendFormat("<td class=\"column-value\">{0}</td>", value);
                }
                else
                {
                    sb.AppendFormat("<td colspan=\"2\">{0}</td>", line);
                }
                sb.Append("</tr>");
            }

            sb.Append("</table>");
            return new HtmlString(sb.ToString());
        }

        public static IHtmlContent SettingEditorFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            string parentSelector = null,
            object additionalViewData = null)
        {
            return SettingEditorFor(
                helper,
                expression,
                helper.EditorFor(expression, additionalViewData),
                parentSelector);
        }

        public static IHtmlContent SettingEditorFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            Func<TModel, HelperResult> editor,
            string parentSelector = null)
        {
            return SettingEditorFor(
                helper,
                expression,
                editor(helper.ViewData.Model),
                parentSelector);
        }

        public static IHtmlContent EnumSettingEditorFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            string parentSelector = null,
            object htmlAttributes = null,
            string optionLabel = null) where TValue : struct
        {
            return SettingEditorFor(
                helper,
                expression,
                helper.DropDownListForEnum(expression, htmlAttributes, optionLabel),
                parentSelector);
        }

        public static IHtmlContent SettingEditorFor<TModel, TValue>(
            this IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            IHtmlContent editor,
            string parentSelector = null)
        {
            Guard.NotNull(expression, nameof(expression));
            Guard.NotNull(editor, nameof(editor));

            var data = helper.ViewData[StoreDependingSettingHelper.ViewDataKey] as StoreDependingSettingData;
            if (data == null || data.ActiveStoreScopeConfiguration <= 0)
                return editor; // CONTROL

            var sb = PooledStringBuilder.Rent("<div class='form-row flex-nowrap multi-store-setting-group'>");
            sb.Append("<div class='col-auto'>");
            sb.Append(SettingOverrideCheckboxInternal(helper, expression, data, parentSelector).ToHtmlString()); // CHECK
            sb.Append("</div>");
            sb.Append("<div class='col multi-store-setting-control'>");
            sb.Append(editor.ToHtmlString()); // CONTROL
            sb.Append("</div></div>");

            return new HtmlString(sb.ToStringAndReturn());
        }

        private static IHtmlContent SettingOverrideCheckboxInternal<TModel, TValue>(
            IHtmlHelper<TModel> helper,
            Expression<Func<TModel, TValue>> expression,
            StoreDependingSettingData data,
            string parentSelector = null)
        {
            var fieldPrefix = helper.ViewData.TemplateInfo.HtmlFieldPrefix;
            var settingKey = GetExpressionText(helper, expression);
            var localizeService = helper.Resolve<ILocalizationService>();

            if (fieldPrefix.HasValue())
            {
                settingKey = fieldPrefix + "." + settingKey;
            }
            else if (data.RootSettingClass.HasValue() && !settingKey.StartsWith(data.RootSettingClass + ".", StringComparison.OrdinalIgnoreCase))
            {
                settingKey = data.RootSettingClass + "." + settingKey;
            }    

            var overrideForStore = data.OverrideSettingKeys.Contains(settingKey);
            var fieldId = settingKey.EnsureEndsWith("_OverrideForStore");

            var sb = PooledStringBuilder.Rent();
            sb.Append("<label class='switch switch-blue multi-store-override-switch'>");

            sb.AppendFormat("<input type='checkbox' id='{0}' name='{0}' class='multi-store-override-option'", fieldId);
            sb.AppendFormat(" onclick='SmartStore.Admin.checkOverriddenStoreValue(this)' data-parent-selector='{0}'{1} />",
                parentSelector.EmptyNull(), overrideForStore ? " checked" : "");

            sb.AppendFormat("<span class='switch-toggle' data-on='{0}' data-off='{1}'></span>",
                localizeService.GetResource("Common.On").Truncate(3),
                localizeService.GetResource("Common.Off").Truncate(3));
            //sb.Append("</label>");
            // Controls are not floating, so line-break prevents different distances between them.
            sb.Append("</label>\r\n");

            return new HtmlString(sb.ToStringAndReturn());
        }

        public static IHtmlContent CollapsedText(this IHtmlHelper helper, string text)
        {
            if (text.IsEmpty())
                return HtmlString.Empty;

            var catalogSettings = helper.Resolve<CatalogSettings>();

            if (!catalogSettings.EnableHtmlTextCollapser)
                return new HtmlString(text);

            string result = "<div class='more-less' data-max-height='{0}'><div class='more-block'>{1}</div></div>".FormatWith(
                catalogSettings.HtmlTextCollapsedHeight, text
            );

            return new HtmlString(result);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent IconForFileExtension(this IHtmlHelper helper, string fileExtension, bool renderLabel = false)
        {
            return IconForFileExtension(helper, fileExtension, null, renderLabel);
        }

        public static IHtmlContent IconForFileExtension(this IHtmlHelper helper, string fileExtension, string extraCssClasses = null, bool renderLabel = false)
        {
            Guard.NotNull(helper, nameof(helper));
            Guard.NotEmpty(fileExtension, nameof(fileExtension));

            var icon = "far fa-file";
            var ext = fileExtension;

            if (ext != null && ext.StartsWith("."))
            {
                ext = ext.Substring(1);
            }

            if (ext.HasValue())
            {
                switch (ext.ToLowerInvariant())
                {
                    case "pdf":
                        icon = "far fa-file-pdf";
                        break;
                    case "doc":
                    case "docx":
                    case "docm":
                    case "odt":
                    case "dot":
                    case "dotx":
                    case "dotm":
                        icon = "far fa-file-word";
                        break;
                    case "xls":
                    case "xlsx":
                    case "xlsm":
                    case "xlsb":
                    case "ods":
                        icon = "far fa-file-excel";
                        break;
                    case "csv":
                    case "tab":
                        icon = "fa fa-file-csv";
                        break;
                    case "ppt":
                    case "pptx":
                    case "pptm":
                    case "ppsx":
                    case "odp":
                    case "potx":
                    case "pot":
                    case "potm":
                    case "pps":
                    case "ppsm":
                        icon = "far fa-file-powerpoint";
                        break;
                    case "zip":
                    case "rar":
                    case "7z":
                        icon = "far fa-file-archive";
                        break;
                    case "png":
                    case "jpg":
                    case "jpeg":
                    case "bmp":
                    case "psd":
                        icon = "far fa-file-image";
                        break;
                    case "mp3":
                    case "wav":
                    case "ogg":
                    case "wma":
                        icon = "far fa-file-audio";
                        break;
                    case "mp4":
                    case "mkv":
                    case "wmv":
                    case "avi":
                    case "asf":
                    case "mpg":
                    case "mpeg":
                        icon = "far fa-file-video";
                        break;
                    case "txt":
                        icon = "far fa-file-alt";
                        break;
                    case "exe":
                        icon = "fa fa-cog";
                        break;
                    case "xml":
                    case "html":
                    case "htm":
                        icon = "far fa-file-code";
                        break;
                }
            }

            var label = ext.NaIfEmpty().ToUpper();

            var result = "<i class='fa-fw {0}{1}' title='{2}'></i>".FormatInvariant(
                icon,
                extraCssClasses.HasValue() ? " " + extraCssClasses : "",
                label);

            if (renderLabel)
            {
                if (ext.IsEmpty())
                {
                    result = "<span class='text-muted'>{0}</span>".FormatInvariant("".NaIfEmpty());
                }
                else
                {
                    result = result + "<span class='ml-1'>{0}</span>".FormatInvariant(label);
                }
            }

            return new HtmlString(result);
        }

        #region Media

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent MediaViewer(this IHtmlHelper helper, MediaFileInfo file, object htmlAttributes = null)
        {
            return MediaInternal(helper, file, true, 0, CommonHelper.ObjectToDictionary(htmlAttributes));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent MediaViewer(this IHtmlHelper helper, MediaFileInfo file, IDictionary<string, object> htmlAttributes)
        {
            return MediaInternal(helper, file, true, 0, htmlAttributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent MediaThumbnail(this IHtmlHelper helper, MediaFileInfo file, int size, object htmlAttributes = null)
        {
            return MediaInternal(helper, file, false, size, CommonHelper.ObjectToDictionary(htmlAttributes));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static IHtmlContent MediaThumbnail(this IHtmlHelper helper, MediaFileInfo file, int size, IDictionary<string, object> htmlAttributes)
        {
            return MediaInternal(helper, file, false, size, htmlAttributes);
        }

        private static IHtmlContent MediaInternal(
            IHtmlHelper helper,
            MediaFileInfo file,
            bool renderViewer,
            int size,
            IDictionary<string, object> htmlAttributes)
        {
            if (file?.File == null)
            {
                return HtmlString.Empty;
            }

            var mediaType = file.MediaType.NullEmpty() ?? "image";

            // Validate size parameter.
            if (mediaType != "image" && !renderViewer)
            {
                Guard.IsPositive(size, nameof(size), $"The size must be greater than 0 to get a thumbnail for type '{mediaType.NaIfEmpty()}'.");
            }

            var f = file?.File;

            var model = new MediaTemplateModel(file, renderViewer)
            {
                ThumbSize = size,
                HtmlAttributes = htmlAttributes
            };

            if (htmlAttributes.TryGetValue("alt", out var alt))
            {
                htmlAttributes.Remove("alt");
            }

            if (htmlAttributes.TryGetValue("title", out var title))
            {
                htmlAttributes.Remove("title");
            }

            //alt != null ? (string)alt : f?.GetLocalized(x => x.Alt).Value

            model.Alt = (string)(alt ?? f?.GetLocalized(x => x.Alt).Value);
            model.Title = (string)(title ?? f?.GetLocalized(x => x.Title).Value);

            // Media type names are lowercase, the template files are not, and view lookup is case-sensitive on Linux.
            var template = _mediaTemplateNames.TryGetValue(mediaType, out var name) ? name : mediaType;

            return helper.PartialAsync("MediaTemplates/" + template, model).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Maps each <see cref="MediaType"/> name to its template in Views/Shared/MediaTemplates.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> _mediaTemplateNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [MediaType.Image] = "Image",
            [MediaType.Video] = "Video",
            [MediaType.Audio] = "Audio",
            [MediaType.Document] = "Document",
            [MediaType.Text] = "Text",
            [MediaType.Binary] = "Bin"
        };

        #endregion
    }
}

