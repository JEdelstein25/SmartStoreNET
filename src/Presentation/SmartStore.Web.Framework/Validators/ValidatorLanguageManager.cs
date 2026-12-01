using System.Globalization;
using FluentValidation.Resources;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Services.Localization;

namespace SmartStore.Web.Framework.Validators
{
    /// <summary>
    /// Takes FluentValidation's messages from the "Validation." string resources of the working language.
    /// </summary>
    public class ValidatorLanguageManager : LanguageManager
    {
        private static readonly IHttpContextAccessor _httpContextAccessor = new HttpContextAccessor();

        public override string GetString(string key, CultureInfo culture = null)
        {
            string result = base.GetString(key, culture);

            var services = _httpContextAccessor.HttpContext?.RequestServices;
            if (services != null && DataSettings.DatabaseIsInstalled())
            {
                // (Perf) although FV expects a culture parameter, we gonna ignore it.
                // It's highly unlikely that it is anything different than our WorkingLanguage.
                var localization = services.GetRequiredService<ILocalizationService>();
                result = localization.GetResource("Validation." + key, logIfNotFound: false, defaultValue: result, returnEmptyIfNotFound: true);
            }

            return result;
        }
    }
}
