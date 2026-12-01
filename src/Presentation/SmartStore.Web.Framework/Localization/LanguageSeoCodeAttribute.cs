using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Localization;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Filters;

namespace SmartStore.Web.Framework.Localization
{
    /// <summary>
    /// Attribute which ensures that store URL contains a language SEO code if "SEO friendly URLs with multiple languages" setting is enabled
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public class LanguageSeoCodeAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
    {
        public int Order { get; set; }

        public virtual void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            var request = filterContext?.HttpContext?.Request;
            if (request == null)
                return;

            // Don't apply filter to child methods.
            if (filterContext.IsChildAction())
                return;

            //only GET requests
            if (!HttpMethods.IsGet(request.Method))
                return;

            // ensure that this route is registered and localizable (MapLocalizedRoute or the SEO slug route)
            if (!LocalizedRoute.IsLocalizedRequest(filterContext.HttpContext))
                return;

            if (!DataSettings.DatabaseIsInstalled())
                return;

            var services = filterContext.HttpContext.RequestServices;
            var localizationSettings = services.GetRequiredService<LocalizationSettings>();
            if (!localizationSettings.SeoFriendlyUrlsForLanguagesEnabled)
                return;

            // Process current URL
            var workContext = services.GetRequiredService<IWorkContext>();
            var languageService = services.GetRequiredService<ILanguageService>();
            var workingLanguage = workContext.WorkingLanguage;
            var helper = new LocalizedUrlHelper(request, true);
            var defaultSeoCode = languageService.GetDefaultLanguageSeoCode();

            if (helper.IsLocalizedUrl(out var seoCode))
            {
                if (!languageService.IsPublishedLanguage(seoCode))
                {
                    // Language is not defined in system or not assigned to store
                    if (localizationSettings.InvalidLanguageRedirectBehaviour == InvalidLanguageRedirectBehaviour.ReturnHttp404)
                    {
                        filterContext.Result = HandleExceptionFilter.Create404Result(filterContext);

                        var seoCodeReplacement = localizationSettings.DefaultLanguageRedirectBehaviour == DefaultLanguageRedirectBehaviour.PrependSeoCodeAndRedirect
                            ? workingLanguage.GetTwoLetterISOLanguageName()
                            : string.Empty;

                        // Links in the NotFound page use it instead of the invalid code (LocalizedLinkGenerator).
                        filterContext.HttpContext.Items[LocalizedRoute.SeoCodeReplacementKey] = seoCodeReplacement;
                    }
                    else if (localizationSettings.InvalidLanguageRedirectBehaviour == InvalidLanguageRedirectBehaviour.FallbackToWorkingLanguage)
                    {
                        helper.StripSeoCode();
                        filterContext.Result = new RedirectResult(helper.GetAbsolutePath(), !request.IsLocal());
                    }
                }
                else
                {
                    // Redirect default language (if desired)
                    if (seoCode == defaultSeoCode && localizationSettings.DefaultLanguageRedirectBehaviour == DefaultLanguageRedirectBehaviour.StripSeoCode)
                    {
                        helper.StripSeoCode();
                        filterContext.Result = new RedirectResult(helper.GetAbsolutePath(), !request.IsLocal());
                    }
                }

                // Already localized URL, skip the rest
                return;
            }

            // Keep default language prefixless (if desired)
            if (workingLanguage.UniqueSeoCode == defaultSeoCode && (int)(localizationSettings.DefaultLanguageRedirectBehaviour) > 0)
            {
                return;
            }

            // Add language code to URL
            helper.PrependSeoCode(workingLanguage.UniqueSeoCode);
            filterContext.Result = new RedirectResult(helper.GetAbsolutePath());
        }
    }
}
