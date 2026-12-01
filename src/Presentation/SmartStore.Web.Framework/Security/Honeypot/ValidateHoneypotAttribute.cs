using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Logging;

namespace SmartStore.Web.Framework.Security
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true, AllowMultiple = true)]
    public class ValidateHoneypotAttribute : Attribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationFilterContext filterContext)
        {
            var services = filterContext.HttpContext.RequestServices;

            if (!services.GetRequiredService<SecuritySettings>().EnableHoneypotProtection)
                return;

            var isBot = Honeypot.IsBot(filterContext.HttpContext);
            if (!isBot)
                return;

            var logger = services.GetService<ILoggerFactory>()?.CreateLogger<ValidateHoneypotAttribute>() ?? NullLogger.Instance;
            logger.Warn("Honeypot detected a bot and rejected the request.");

            var redirectUrl = services.GetRequiredService<IWebHelper>().GetThisPageUrl(true);
            filterContext.Result = new RedirectResult(redirectUrl);
        }
    }
}
