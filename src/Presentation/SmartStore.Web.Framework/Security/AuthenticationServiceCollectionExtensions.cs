using System;
using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Authentication;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Security
{
    public static class AuthenticationServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the customer cookie authentication scheme (<see cref="CookieAuthenticationService.AuthenticationScheme"/>, the default scheme)
        /// with the values of the former web.config &lt;forms&gt; element, persists the Data Protection keys under App_Data so that
        /// auth cookies survive restarts, and sets SameSite and Secure of every cookie per request (see <see cref="ApplyCookiePolicy"/>).
        /// The host calls <c>app.UseCookiePolicy()</c> before <c>app.UseAuthentication()</c>.
        /// </summary>
        /// <param name="dataProtectionKeysPath">The directory of the Data Protection keys. Default: ~/App_Data/DataProtection-Keys.</param>
        public static IServiceCollection AddSmartAuthentication(this IServiceCollection services, string dataProtectionKeysPath = null)
        {
            Guard.NotNull(services, nameof(services));

            services.AddDataProtection()
                .SetApplicationName("SmartStore")
                .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath ?? CommonHelper.MapPath("~/App_Data/DataProtection-Keys")));

            services.AddAuthentication(CookieAuthenticationService.AuthenticationScheme)
                .AddCookie(CookieAuthenticationService.AuthenticationScheme, o =>
                {
                    o.Cookie.Name = "SMARTSTORE.AUTH";
                    o.Cookie.HttpOnly = true;
                    o.Cookie.Path = "/";
                    o.ExpireTimeSpan = TimeSpan.FromMinutes(43200);
                    o.SlidingExpiration = true;
                    o.LoginPath = "/login";
                });

            services.Configure<CookiePolicyOptions>(o =>
            {
                o.OnAppendCookie = ctx => ApplyCookiePolicy(ctx.Context, ctx.CookieOptions);
                o.OnDeleteCookie = ctx => ApplyCookiePolicy(ctx.Context, ctx.CookieOptions);
            });

            return services;
        }

        /// <summary>
        /// Secure cookies (all cookies over HTTPS) get <see cref="PrivacySettings.SameSiteMode"/> of the current store, others Lax.
        /// SameSite=None is dropped for user agents that don't support it (<see cref="SameSiteBrowserDetector"/>).
        /// Replaces the SameSite handling of the former SmartUrlRoutingModule.
        /// </summary>
        private static void ApplyCookiePolicy(HttpContext httpContext, CookieOptions options)
        {
            var secure = options.Secure || httpContext.Request.IsHttps();
            options.Secure = secure;

            if (secure)
            {
                var privacySettings = DataSettings.DatabaseIsInstalled() ? httpContext.RequestServices.GetService<PrivacySettings>() : null;
                options.SameSite = (SameSiteMode)(privacySettings?.SameSiteMode ?? SameSiteType.Lax);
            }
            else
            {
                options.SameSite = SameSiteMode.Lax;
            }

            if (options.SameSite == SameSiteMode.None && SameSiteBrowserDetector.DisallowsSameSiteNone(httpContext.Request.Headers.UserAgent))
            {
                options.SameSite = SameSiteMode.Unspecified;
            }
        }
    }
}
