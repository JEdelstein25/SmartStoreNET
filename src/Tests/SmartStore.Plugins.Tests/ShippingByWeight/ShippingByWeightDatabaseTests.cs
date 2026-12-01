using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Autofac;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Data;
using SmartStore.Data;
using SmartStore.Data.Setup;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Data.Tests;
using SmartStore.Data.Tests.Legacy;
using SmartStore.Services.Directory;
using SmartStore.Services.Shipping;
using SmartStore.Services.Stores;
using SmartStore.ShippingByWeight;
using SmartStore.ShippingByWeight.Data;
using SmartStore.ShippingByWeight.Domain;
using SmartStore.ShippingByWeight.Services;

namespace SmartStore.Plugins.Tests.ShippingByWeight
{
    /// <summary>
    /// The ShippingByWeight plugin's EF Core context on a 4.2 shop's table (SQL Server) and on a new database (SQL Server and PostgreSQL),
    /// through the plugin's own registrations and service.
    /// </summary>
    [TestFixture]
    public class ShippingByWeightDatabaseTests
    {
        [TearDown]
        public void ResetDataSettings()
        {
            DataSettings.Current.Reset();
        }

        [Test]
        public void Install_into_a_new_database_creates_the_4_2_columns_and_finds_rates()
        {
            using var db = TestDatabase.Create(createSchema: false);
            using (var ctx = db.CreateContext())
            {
                new InstallDatabaseInitializer().InitializeDatabase(ctx);
            }

            using (var ctx = CreateContext(db.DataProvider, db.ConnectionString))
            {
                Assert.That(PluginDatabase.Install(ctx), Is.True);
            }

            Assert.That(InstalledColumns(db.DataProvider, db.ConnectionString), Is.EqualTo(FixtureColumns()));

            using var container = BuildContainer(db.DataProvider, db.ConnectionString);
            using (var scope = container.BeginLifetimeScope())
            {
                var service = scope.Resolve<IShippingByWeightService>();
                service.InsertShippingByWeightRecord(new ShippingByWeightRecord { ShippingMethodId = 1, From = 0m, To = 10m, ShippingChargeAmount = 5.25m });
                service.InsertShippingByWeightRecord(new ShippingByWeightRecord { ShippingMethodId = 1, Zip = "10*, 20095", From = 0m, To = 10m, ShippingChargeAmount = 7.5m });
                service.InsertShippingByWeightRecord(new ShippingByWeightRecord { ShippingMethodId = 1, StoreId = 2, CountryId = 3, Zip = "80*", From = 2.5m, To = 20m, ShippingChargeAmount = 9m, SmallQuantitySurcharge = 1.99m, SmallQuantityThreshold = 30m });
            }

            using (var scope = container.BeginLifetimeScope())
            {
                var service = scope.Resolve<IShippingByWeightService>();

                // A zip pattern wins over the catch-all record; weights match From and To inclusive.
                Assert.That(service.FindRecord(1, 1, 3, 5m, "10115")?.ShippingChargeAmount, Is.EqualTo(7.5m));
                Assert.That(service.FindRecord(1, 1, 3, 10m, "20095")?.ShippingChargeAmount, Is.EqualTo(7.5m));
                Assert.That(service.FindRecord(1, 1, 3, 0m, null)?.ShippingChargeAmount, Is.EqualTo(5.25m));
                Assert.That(service.FindRecord(1, 1, 3, 10.01m, null), Is.Null);
                Assert.That(service.FindRecord(2, 1, 3, 5m, null), Is.Null);

                // Store 2 and country 3 only.
                var specific = service.FindRecord(1, 2, 3, 15m, "80331");
                Assert.That(specific, Is.Not.Null);
                Assert.That((specific.ShippingChargeAmount, specific.SmallQuantitySurcharge, specific.SmallQuantityThreshold), Is.EqualTo((9m, 1.99m, 30m)));
                Assert.That(service.FindRecord(1, 1, 3, 15m, "80331"), Is.Null);
                Assert.That(service.FindRecord(1, 2, 4, 15m, "80331"), Is.Null);

                Assert.That(service.GetShippingByWeightRecords(0, 2).TotalCount, Is.EqualTo(3));
            }

            using (var ctx = CreateContext(db.DataProvider, db.ConnectionString))
            {
                PluginDatabase.Uninstall(ctx);
            }

            Assert.That(InstalledColumns(db.DataProvider, db.ConnectionString), Is.Empty);
        }

        [Test]
        public void Install_into_a_4_2_shop_keeps_its_rows_and_uninstall_drops_table_and_history()
        {
            using var legacy = LegacyDatabase.CreateFromFixture();

            // Rows as 4.2 wrote them; the second leaves SmallQuantitySurcharge and SmallQuantityThreshold to their defaults.
            legacy.Execute(@"
INSERT INTO ShippingByWeight (StoreId, CountryId, ShippingMethodId, [From], [To], UsePercentage, ShippingChargePercentage, ShippingChargeAmount, SmallQuantitySurcharge, SmallQuantityThreshold, Zip)
VALUES (1, 81, 2, 0.5, 30, 0, 0, 4.9, 2.5, 25, N'4*, 5*');
INSERT INTO ShippingByWeight (StoreId, CountryId, ShippingMethodId, [From], [To], UsePercentage, ShippingChargePercentage, ShippingChargeAmount)
VALUES (0, 0, 2, 0, 1000, 1, 3.75, 0);");

            var schema = legacy.SchemaSnapshot();
            var history = History(legacy);

            var provider = new SqlServerDataProvider();
            using (var ctx = CreateContext(provider, legacy.ConnectionString))
            {
                Assert.DoesNotThrow(() => PluginDatabase.EnsureAtHead(ctx));
                Assert.That(PluginDatabase.Install(ctx), Is.False);
            }

            Assert.That(legacy.SchemaSnapshot(), Is.EqualTo(schema));
            Assert.That(History(legacy), Is.EqualTo(history));

            using (var container = BuildContainer(provider, legacy.ConnectionString))
            using (var scope = container.BeginLifetimeScope())
            {
                var service = scope.Resolve<IShippingByWeightService>();
                var rows = service.GetShippingByWeightRecords().ToList();

                Assert.That(rows.Select(x => (x.StoreId, x.CountryId, x.ShippingMethodId, x.From, x.To, x.UsePercentage, x.ShippingChargePercentage,
                    x.ShippingChargeAmount, x.SmallQuantitySurcharge, x.SmallQuantityThreshold, x.Zip)),
                    Is.EqualTo(new[]
                    {
                        (0, 0, 2, 0m, 1000m, true, 3.75m, 0m, 0m, 0m, (string)null),
                        (1, 81, 2, 0.5m, 30m, false, 0m, 4.9m, 2.5m, 25m, "4*, 5*")
                    }));

                Assert.That(service.FindRecord(2, 1, 81, 12m, "50667")?.ShippingChargeAmount, Is.EqualTo(4.9m));
                Assert.That(service.FindRecord(2, 1, 81, 12m, null)?.ShippingChargePercentage, Is.EqualTo(3.75m));
            }

            using (var ctx = CreateContext(provider, legacy.ConnectionString))
            {
                PluginDatabase.Uninstall(ctx);
            }

            Assert.That(legacy.Scalar("SELECT OBJECT_ID('dbo.ShippingByWeight')"), Is.EqualTo(DBNull.Value));
            Assert.That(history.Count(x => x.EndsWith("|SmartStore.ShippingByWeight", StringComparison.Ordinal)), Is.EqualTo(3));
            Assert.That(History(legacy), Is.EqualTo(history.Where(x => !x.EndsWith("|SmartStore.ShippingByWeight", StringComparison.Ordinal))));
        }

        private static ShippingByWeightObjectContext CreateContext(IEfDataProvider provider, string connectionString)
        {
            return new ShippingByWeightObjectContext(PluginObjectContext.CreateOptions<ShippingByWeightObjectContext>(provider, connectionString));
        }

        /// <summary>
        /// The plugin's DependencyRegistrar with the services it needs from the host.
        /// </summary>
        private static IContainer BuildContainer(IEfDataProvider provider, string connectionString)
        {
            DataSettings.Current.DataProvider = provider is PostgreSqlDataProvider ? "postgresql" : "sqlserver";
            DataSettings.Current.DataConnectionString = connectionString;

            var builder = new ContainerBuilder();
            builder.RegisterInstance(provider).As<IEfDataProvider>();
            builder.Register(c => DataSettings.Current).As<DataSettings>();
            builder.RegisterInstance(Mock.Of<IStoreService>());
            builder.RegisterInstance(Mock.Of<IShippingService>());
            builder.RegisterInstance(Mock.Of<ICountryService>());
            new DependencyRegistrar().Register(builder, null, true);
            return builder.Build();
        }

        /// <summary>
        /// Column|nullable|precision,scale of the 4.2 ShippingByWeight table, from Fixtures/legacy-columns.json; nvarchar(max) as "max".
        /// </summary>
        private static List<string> FixtureColumns()
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "legacy-columns.json")));
            var columns = json.RootElement.GetProperty("tables").GetProperty("ShippingByWeight").GetProperty("columns");

            return columns.EnumerateObject()
                .Select(c =>
                {
                    var v = c.Value;
                    var size = v.GetProperty("type").GetString() switch
                    {
                        "decimal" => $"{v.GetProperty("precision").GetInt32()},{v.GetProperty("scale").GetInt32()}",
                        "nvarchar" when v.GetProperty("maxLength").GetInt32() == -1 => "max",
                        _ => ""
                    };
                    var hasDefault = v.GetProperty("default").ValueKind == JsonValueKind.String;
                    return $"{c.Name}|{v.GetProperty("nullable").GetBoolean()}|{size}|{hasDefault}";
                })
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// The same lines for the installed table, from INFORMATION_SCHEMA on SQL Server and PostgreSQL. Unbounded text is "max"
        /// (nvarchar(max) on SQL Server, text on PostgreSQL); the identity default of PostgreSQL's Id does not count as a default.
        /// </summary>
        private static List<string> InstalledColumns(IEfDataProvider provider, string connectionString)
        {
            using var ctx = CreateContext(provider, connectionString);
            var connection = ctx.Database.GetDbConnection();
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT COLUMN_NAME, IS_NULLABLE, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, NUMERIC_PRECISION, NUMERIC_SCALE, COLUMN_DEFAULT
FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ShippingByWeight'";

            var lines = new List<string>();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var type = reader.GetString(2);
                var size = type switch
                {
                    "decimal" or "numeric" => $"{Convert.ToInt32(reader.GetValue(4))},{Convert.ToInt32(reader.GetValue(5))}",
                    "nvarchar" when Convert.ToInt32(reader.GetValue(3)) == -1 => "max",
                    "text" => "max",
                    _ => ""
                };
                var hasDefault = !reader.IsDBNull(6) && !reader.GetString(6).StartsWith("nextval(", StringComparison.Ordinal);
                lines.Add($"{reader.GetString(0)}|{reader.GetString(1) == "YES"}|{size}|{hasDefault}");
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        private static List<string> History(LegacyDatabase legacy)
        {
            using var connection = legacy.OpenConnection();
            using var command = new SqlCommand("SELECT CONCAT(MigrationId, '|', ContextKey) FROM __MigrationHistory", connection);
            using var reader = command.ExecuteReader();

            var rows = new List<string>();
            while (reader.Read())
            {
                rows.Add(reader.GetString(0));
            }

            rows.Sort(StringComparer.Ordinal);
            return rows;
        }
    }
}
