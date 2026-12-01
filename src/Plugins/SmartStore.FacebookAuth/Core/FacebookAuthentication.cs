using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Services.Configuration;

namespace SmartStore.FacebookAuth.Core
{
    /// <summary>
    /// Registers the ASP.NET Core Facebook scheme. App id and secret are per store (<see cref="FacebookExternalAuthSettings"/>),
    /// so <see cref="FacebookOptions"/> are built per request for the current store and cached per store and credentials.
    /// </summary>
    public static class FacebookAuthentication
    {
        public const string Scheme = FacebookDefaults.AuthenticationScheme;

        /// <summary>
        /// Short-lived cookie that holds the Facebook identity between the callback and <c>LoginComplete</c>.
        /// </summary>
        public const string ExternalCookieScheme = "SmartStore.FacebookAuth.External";

        /// <summary>
        /// Shown to admins in Configure and registered in their Facebook apps; must not change.
        /// </summary>
        public const string CallbackPath = "/Plugins/SmartStore.FacebookAuth/logincallback/";

        // The authentication middleware initializes every remote handler on every request, and FacebookOptions.Validate
        // throws without an app id. Stores without keys get this placeholder; Login refuses to challenge for them.
        internal const string Unconfigured = "unconfigured";

        /// <summary>
        /// Adds the Facebook scheme, its external cookie and the per-store options. Expects AddAuthentication() to have run.
        /// </summary>
        public static void AddServices(IServiceCollection services)
        {
            new AuthenticationBuilder(services)
                .AddCookie(ExternalCookieScheme, o =>
                {
                    o.Cookie.Name = "SMARTSTORE.FBAUTH";
                    o.ExpireTimeSpan = TimeSpan.FromMinutes(10);
                    o.SlidingExpiration = false;
                })
                .AddFacebook(Scheme, o =>
                {
                    o.SignInScheme = ExternalCookieScheme;
                    o.CallbackPath = CallbackPath;
                    // FacebookOptions requests the email scope and the id, name, email, first_name and last_name fields.
                    o.SaveTokens = true;
                    o.Events.OnRemoteFailure = OnRemoteFailure;
                });

            services.AddSingleton<IConfigureOptions<FacebookOptions>, FacebookStoreOptionsSetup>();
            services.AddSingleton<IOptionsMonitorCache<FacebookOptions>, FacebookStoreOptionsCache>();
        }

        /// <summary>
        /// Denied or failed sign-ins go to LoginComplete, which finds no Facebook identity and shows an error.
        /// </summary>
        private static Task OnRemoteFailure(RemoteFailureContext context)
        {
            context.HttpContext.RequestServices.GetService<ILoggerFactory>()?
                .CreateLogger(typeof(FacebookAuthentication).FullName)
                .LogWarning(context.Failure, "Facebook sign-in failed.");

            context.Response.Redirect(context.Properties?.RedirectUri ?? "/");
            context.HandleResponse();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// The Facebook app credentials of the store that serves the request.
    /// </summary>
    public sealed class FacebookStoreCredentials
    {
        public int StoreId { get; private set; }
        public string AppId { get; private set; }
        public string AppSecret { get; private set; }
        public bool IsConfigured => AppId.HasValue() && AppSecret.HasValue();

        public static FacebookStoreCredentials Get(HttpContext httpContext)
        {
            var credentials = new FacebookStoreCredentials();
            var services = httpContext?.RequestServices;

            if (services == null || !DataSettings.DatabaseIsInstalled())
            {
                return credentials;
            }

            var store = services.GetService<IStoreContext>()?.CurrentStore;
            var settingService = services.GetService<ISettingService>();
            if (store == null || settingService == null)
            {
                return credentials;
            }

            var settings = settingService.LoadSetting<FacebookExternalAuthSettings>(store.Id);
            credentials.StoreId = store.Id;
            credentials.AppId = settings.ClientKeyIdentifier;
            credentials.AppSecret = settings.ClientSecret;
            return credentials;
        }
    }

    internal sealed class FacebookStoreOptionsSetup : IConfigureNamedOptions<FacebookOptions>
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public FacebookStoreOptionsSetup(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public void Configure(FacebookOptions options) => Configure(Options.DefaultName, options);

        public void Configure(string name, FacebookOptions options)
        {
            if (name != FacebookAuthentication.Scheme)
            {
                return;
            }

            var credentials = FacebookStoreCredentials.Get(_httpContextAccessor.HttpContext);
            options.AppId = credentials.IsConfigured ? credentials.AppId : FacebookAuthentication.Unconfigured;
            options.AppSecret = credentials.IsConfigured ? credentials.AppSecret : FacebookAuthentication.Unconfigured;
        }
    }

    /// <summary>
    /// Replaces the options cache for <see cref="FacebookOptions"/> so that <c>IOptionsMonitor.Get</c> returns the options of the
    /// current store. The key includes the credentials, so saved changes take effect on the next request.
    /// </summary>
    internal sealed class FacebookStoreOptionsCache : IOptionsMonitorCache<FacebookOptions>
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ConcurrentDictionary<string, Lazy<FacebookOptions>> _cache = new ConcurrentDictionary<string, Lazy<FacebookOptions>>(StringComparer.Ordinal);

        public FacebookStoreOptionsCache(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private string GetKey(string name)
        {
            var credentials = FacebookStoreCredentials.Get(_httpContextAccessor.HttpContext);
            return string.Join("|", name ?? Options.DefaultName, credentials.StoreId, credentials.AppId, credentials.AppSecret);
        }

        public FacebookOptions GetOrAdd(string name, Func<FacebookOptions> createOptions)
        {
            return _cache.GetOrAdd(GetKey(name), _ => new Lazy<FacebookOptions>(createOptions)).Value;
        }

        public bool TryAdd(string name, FacebookOptions options)
        {
            return _cache.TryAdd(GetKey(name), new Lazy<FacebookOptions>(() => options));
        }

        public bool TryRemove(string name)
        {
            var prefix = (name ?? Options.DefaultName) + "|";
            var removed = false;
            foreach (var key in _cache.Keys.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)))
            {
                removed |= _cache.TryRemove(key, out _);
            }

            return removed;
        }

        public void Clear() => _cache.Clear();
    }
}
