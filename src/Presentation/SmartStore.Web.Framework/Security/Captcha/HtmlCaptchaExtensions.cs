using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Security
{
    public static class HtmlCaptchaExtensions
    {
        public static IHtmlContent GenerateCaptcha(this IHtmlHelper helper)
        {
            var services = helper.ViewContext.HttpContext.RequestServices;
            var captchaSettings = services.GetRequiredService<CaptchaSettings>();

            if (captchaSettings.CanDisplayCaptcha)
            {
                var workContext = services.GetRequiredService<IWorkContext>();
                var widgetUrl = CommonHelper.GetAppSetting<string>("g:RecaptchaWidgetUrl");
                var ident = CommonHelper.GenerateRandomDigitCode(5).ToString();
                var elementId = "recaptcha" + ident;
                var siteKey = captchaSettings.ReCaptchaPublicKey;
                var callbackName = "recaptchaOnload" + ident;

                var url = "{0}?onload={1}&render=explicit&hl={2}".FormatInvariant(
                    widgetUrl,
                    callbackName,
                    workContext.WorkingLanguage.UniqueSeoCode.EmptyNull().ToLower()
                );

                var script = new[]
                {
                    "<script>",
                    "	var {0} = function() {{".FormatInvariant(callbackName),
                    "		renderGoogleRecaptcha('{0}', '{1}', {2});".FormatInvariant(elementId, siteKey, captchaSettings.UseInvisibleReCaptcha.ToString().ToLower()),
                    "	};",
                    "</script>",
                    "<div id='{0}' class='g-recaptcha' data-sitekey='{1}'></div>".FormatInvariant(elementId, siteKey),
                    "<script src='{0}' async defer></script>".FormatInvariant(url),
                }.StrJoin("");

                return new HtmlString(script);
            }

            return HtmlString.Empty;
        }
    }
}
