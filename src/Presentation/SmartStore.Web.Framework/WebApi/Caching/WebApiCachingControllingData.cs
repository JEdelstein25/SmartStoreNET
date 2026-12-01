using System;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Plugins;

namespace SmartStore.Web.Framework.WebApi.Caching
{
    /// <summary>
    /// The Web API settings and plugin state that every API request reads, cached without expiration until <see cref="Remove"/>.
    /// Registered as a singleton.
    /// </summary>
    public class WebApiCachingControllingData
    {
        private readonly object _lock = new object();
        private readonly IMemoryCache _cache;
        private readonly IServiceScopeFactory _scopeFactory;

        public WebApiCachingControllingData(IMemoryCache cache, IServiceScopeFactory scopeFactory)
        {
            _cache = cache;
            _scopeFactory = scopeFactory;
        }

        public static string Key { get; } = "WebApiControllingData";

        public void Remove()
        {
            _cache.Remove(Key);
        }

        public WebApiControllingCacheData Data()
        {
            if (_cache.TryGetValue(Key, out WebApiControllingCacheData data))
            {
                return data;
            }

            lock (_lock)
            {
                if (_cache.TryGetValue(Key, out data))
                {
                    return data;
                }

                using (var scope = _scopeFactory.CreateScope())
                {
                    var plugin = scope.ServiceProvider.GetRequiredService<IPluginFinder>().GetPluginDescriptorBySystemName(WebApiGlobal.PluginSystemName);
                    var settings = scope.ServiceProvider.GetRequiredService<WebApiSettings>();

                    data = new WebApiControllingCacheData
                    {
                        ValidMinutePeriod = settings.ValidMinutePeriod,
                        NoRequestTimestampValidation = settings.NoRequestTimestampValidation,
                        AllowEmptyMd5Hash = settings.AllowEmptyMd5Hash,
                        LogUnauthorized = settings.LogUnauthorized,
                        ApiUnavailable = (plugin == null || !plugin.Installed),
                        PluginVersion = (plugin == null ? "1.0" : plugin.Version.ToString()),
                        MaxTop = settings.MaxTop,
                        MaxExpansionDepth = settings.MaxExpansionDepth
                    };
                }

                _cache.Set(Key, data, new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });
                return data;
            }
        }
    }

    public partial class WebApiControllingCacheData
    {
        public bool ApiUnavailable { get; set; }
        public int ValidMinutePeriod { get; set; }
        public bool NoRequestTimestampValidation { get; set; }
        public bool AllowEmptyMd5Hash { get; set; }
        public bool LogUnauthorized { get; set; }
        public string PluginVersion { get; set; }
        public int MaxTop { get; set; }
        public int MaxExpansionDepth { get; set; }

        public string Version => "{0} {1}".FormatInvariant(WebApiGlobal.MaxApiVersion, PluginVersion);
    }
}
