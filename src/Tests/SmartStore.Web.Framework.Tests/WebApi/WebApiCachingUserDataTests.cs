using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Data;
using SmartStore.Web.Framework.WebApi.Caching;

namespace SmartStore.Web.Framework.Tests.WebApi
{
    [TestFixture]
    public class WebApiCachingUserDataTests
    {
        private const string ConnectionString = "Data Source=webapi-userdata;Mode=Memory;Cache=Shared";

        private SqliteConnection _keepAlive;
        private IHost _host;

        [SetUp]
        public async Task SetUp()
        {
            _keepAlive = new SqliteConnection(ConnectionString);
            _keepAlive.Open();
            Execute("CREATE TABLE \"GenericAttribute\" (\"Id\" INTEGER PRIMARY KEY, \"Value\" TEXT)");
            Execute("INSERT INTO \"GenericAttribute\" VALUES (7, 'True¶pub7¶sec7'), (8, 'True¶pub8¶sec8¶2026-11-01T08:00:00.0000000Z')");

            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = ConnectionString;

            var dataProvider = new Mock<IEfDataProvider>();
            dataProvider.Setup(x => x.CreateConnection(ConnectionString)).Returns(() => new SqliteConnection(ConnectionString));

            _host = await new HostBuilder()
                .ConfigureServices(services =>
                {
                    services.AddMemoryCache();
                    services.AddSingleton(DataSettings.Current);
                    services.AddSingleton(dataProvider.Object);
                    services.AddSingleton<WebApiCachingUserData>();
                })
                .StartAsync();

            // As the HMAC handler leaves it: user 7 made a request, user 8 did not since the data was loaded.
            _host.Services.GetRequiredService<IMemoryCache>().Set(WebApiCachingUserData.Key, new List<WebApiUserCacheData>
            {
                new WebApiUserCacheData { GenericAttributeId = 7, CustomerId = 70, Enabled = true, PublicKey = "pub7", SecretKey = "sec7",
                    LastRequest = new DateTime(2026, 11, 30, 10, 15, 30, 123, DateTimeKind.Utc) },
                new WebApiUserCacheData { GenericAttributeId = 8, CustomerId = 80, Enabled = false, PublicKey = "pub8", SecretKey = "sec8" }
            });
        }

        [TearDown]
        public void TearDown()
        {
            _host.Dispose();
            _keepAlive.Dispose();
            DataSettings.Reload();
        }

        private void Execute(string sql)
        {
            using var command = _keepAlive.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        private string Value(int id)
        {
            using var command = _keepAlive.CreateCommand();
            command.CommandText = "SELECT \"Value\" FROM \"GenericAttribute\" WHERE \"Id\" = " + id;
            return (string)command.ExecuteScalar();
        }

        [Test]
        public async Task Stopping_the_host_writes_the_cached_last_request_times()
        {
            var userData = _host.Services.GetRequiredService<WebApiCachingUserData>();
            Assert.That(userData.Data()[0].LastRequest, Is.Not.Null);
            Assert.That(Value(7), Is.EqualTo("True¶pub7¶sec7"), "nothing is written while the app runs");

            await _host.StopAsync();

            Assert.That(Value(7), Is.EqualTo("True¶pub7¶sec7¶2026-11-30T10:15:30.1230000Z"));
            // Users without a request since loading keep their stored value.
            Assert.That(Value(8), Is.EqualTo("True¶pub8¶sec8¶2026-11-01T08:00:00.0000000Z"));
        }

        [Test]
        public void Remove_writes_the_cached_last_request_times_before_the_data_reloads()
        {
            var userData = _host.Services.GetRequiredService<WebApiCachingUserData>();

            userData.Remove();

            Assert.That(Value(7), Is.EqualTo("True¶pub7¶sec7¶2026-11-30T10:15:30.1230000Z"));
            Assert.That(_host.Services.GetRequiredService<IMemoryCache>().TryGetValue(WebApiCachingUserData.Key, out _), Is.False);
        }
    }
}
