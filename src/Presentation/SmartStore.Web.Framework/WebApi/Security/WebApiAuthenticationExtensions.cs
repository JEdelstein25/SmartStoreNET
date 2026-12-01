using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace SmartStore.Web.Framework.WebApi.Security
{
    public static class WebApiAuthenticationExtensions
    {
        /// <summary>
        /// Registers the Web API's HMAC authentication scheme (<see cref="WebApiGlobal.AuthenticationScheme"/>). It is not the
        /// default scheme: <see cref="WebApiAuthenticateAttribute"/> applies it to the API controllers explicitly.
        /// <see cref="Caching.WebApiCachingControllingData"/> and <see cref="Caching.WebApiCachingUserData"/> come from the
        /// DependencyRegistrar.
        /// </summary>
        public static AuthenticationBuilder AddSmartStoreWebApiAuthentication(this IServiceCollection services)
        {
            Guard.NotNull(services, nameof(services));

            return services
                .AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, WebApiAuthenticationHandler>(WebApiGlobal.AuthenticationScheme, null);
        }
    }
}
