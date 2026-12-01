using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Data;

namespace SmartStore.Web.Framework.WebApi.Caching
{
    /// <summary>
    /// The keys and last request times of the Web API users, cached without expiration until <see cref="Remove"/>.
    /// Registered as a singleton.
    /// </summary>
    /// <remarks>
    /// The last request times are kept in memory and written to their generic attributes when the data is removed
    /// and when the application stops, as the former HttpRuntime.Cache removal callback did. The HMAC replay check
    /// (<see cref="Security.HmacResult.TimestampOlderThanLastRequest"/>) reads them after a restart.
    /// </remarks>
    public class WebApiCachingUserData
    {
        private readonly object _lock = new object();
        private readonly IMemoryCache _cache;
        private readonly IServiceScopeFactory _scopeFactory;

        public WebApiCachingUserData(IMemoryCache cache, IServiceScopeFactory scopeFactory, IHostApplicationLifetime applicationLifetime)
        {
            _cache = cache;
            _scopeFactory = scopeFactory;

            // There is no request at shutdown: the flush gets its own scope and connection.
            applicationLifetime.ApplicationStopping.Register(() =>
            {
                if (_cache.TryGetValue(Key, out List<WebApiUserCacheData> data))
                {
                    StoreLastRequests(data);
                }
            });
        }

        public static string Key { get; } = "WebApiUserData";

        public void Remove()
        {
            lock (_lock)
            {
                if (_cache.TryGetValue(Key, out List<WebApiUserCacheData> data))
                {
                    _cache.Remove(Key);
                    StoreLastRequests(data);
                }
            }
        }

        public List<WebApiUserCacheData> Data()
        {
            if (_cache.TryGetValue(Key, out List<WebApiUserCacheData> data))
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
                    var genericAttributes = scope.ServiceProvider.GetRequiredService<IRepository<GenericAttribute>>();
                    var customers = scope.ServiceProvider.GetRequiredService<IRepository<Customer>>();

                    var attributes = (
                        from a in genericAttributes.TableUntracked
                        join c in customers.TableUntracked on a.EntityId equals c.Id
                        where !c.Deleted && c.Active && a.KeyGroup == "Customer" && a.Key == Key
                        select new
                        {
                            a.Id,
                            a.EntityId,
                            a.Value
                        }).ToList();

                    data = new List<WebApiUserCacheData>();

                    foreach (var attribute in attributes)
                    {
                        if (!string.IsNullOrWhiteSpace(attribute.Value) && !data.Exists(x => x.CustomerId == attribute.EntityId))
                        {
                            string[] arr = attribute.Value.SplitSafe("¶");

                            if (arr.Length > 2)
                            {
                                var apiUser = new WebApiUserCacheData
                                {
                                    GenericAttributeId = attribute.Id,
                                    CustomerId = attribute.EntityId,
                                    Enabled = bool.Parse(arr[0]),
                                    PublicKey = arr[1],
                                    SecretKey = arr[2]
                                };

                                if (arr.Length > 3)
                                    apiUser.LastRequest = DateTime.ParseExact(arr[3], "o", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

                                if (apiUser.IsValid)
                                    data.Add(apiUser);
                            }
                        }
                    }
                }

                _cache.Set(Key, data, new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });
                return data;
            }
        }

        /// <summary>
        /// Writes the last request times to the users' generic attributes, on a connection of its own.
        /// </summary>
        protected virtual void StoreLastRequests(IEnumerable<WebApiUserCacheData> data)
        {
            try
            {
                var dataToStore = data.Where(x => x.LastRequest.HasValue && x.IsValid).ToList();
                if (dataToStore.Count == 0)
                {
                    return;
                }

                using var scope = _scopeFactory.CreateScope();
                var dataSettings = scope.ServiceProvider.GetRequiredService<DataSettings>();
                if (!dataSettings.IsValid())
                {
                    return;
                }

                using var connection = scope.ServiceProvider.GetRequiredService<IEfDataProvider>().CreateConnection(dataSettings.DataConnectionString);
                connection.Open();

                foreach (var user in dataToStore)
                {
                    try
                    {
                        using var command = connection.CreateCommand();
                        // Quoted for PostgreSQL's PascalCase schema; SQL Server accepts quoted identifiers too.
                        // The value is the attribute's text, so no DateTime parameter needs DateTime.SpecifyKind.
                        command.CommandText = "UPDATE \"GenericAttribute\" SET \"Value\" = @value WHERE \"Id\" = @id";

                        var value = command.CreateParameter();
                        value.ParameterName = "@value";
                        value.Value = user.ToString();
                        command.Parameters.Add(value);

                        var id = command.CreateParameter();
                        id.ParameterName = "@id";
                        id.Value = user.GenericAttributeId;
                        command.Parameters.Add(id);

                        command.ExecuteNonQuery();
                    }
                    catch (Exception ex)
                    {
                        ex.Dump();
                    }
                }
            }
            catch (Exception ex)
            {
                ex.Dump();
            }
        }
    }

    public partial class WebApiUserCacheData
    {
        public int GenericAttributeId { get; set; }
        public int CustomerId { get; set; }
        public bool Enabled { get; set; }
        public string PublicKey { get; set; }
        public string SecretKey { get; set; }
        public DateTime? LastRequest { get; set; }

        public bool IsValid => GenericAttributeId != 0 && CustomerId != 0 && !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(SecretKey);
        public override string ToString()
        {
            if (!string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(SecretKey))
            {
                if (!LastRequest.HasValue)
                    return string.Join("¶", Enabled, PublicKey, SecretKey);

                // Always UTC with a Z suffix, so the value parses back to the same time.
                return string.Join("¶", Enabled, PublicKey, SecretKey, DateTime.SpecifyKind(LastRequest.Value, DateTimeKind.Utc).ToString("o"));
            }
            return "";
        }
    }
}
