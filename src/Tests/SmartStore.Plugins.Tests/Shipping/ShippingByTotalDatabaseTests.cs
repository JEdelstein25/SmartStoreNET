using System;
using System.Collections.Generic;
using System.Globalization;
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
using SmartStore.Shipping;
using SmartStore.Shipping.Data;
using SmartStore.Shipping.Domain;
using SmartStore.Shipping.Services;

namespace SmartStore.Plugins.Tests.Shipping
{
    /// <summary>
    /// The Shipping plugin's ShippingByTotal context on a 4.2 shop's table (SQL Server) and on a new database (SQL Server and PostgreSQL),
    /// through the plugin's own registrations and service.
    /// </summary>
    [TestFixture]
    public class ShippingByTotalDatabaseTests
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

            Assert.That(InstalledColumns(db.DataProvider, db.ConnectionString), Is.EqualTo(FixtureColumns(db.DataProvider is PostgreSqlDataProvider)));

            using var container = BuildContainer(db.DataProvider, db.ConnectionString);
            using (var scope = container.BeginLifetimeScope())
            {
                var service = scope.Resolve<IShippingByTotalService>();
                service.InsertShippingByTotalRecord(new ShippingByTotalRecord { ShippingMethodId = 1, From = 0m, To = 49.99m, ShippingChargeAmount = 4.95m });
                service.InsertShippingByTotalRecord(new ShippingByTotalRecord { ShippingMethodId = 1, Zip = "10*, 20095", From = 0m, To = 49.99m, ShippingChargeAmount = 6.5m });
                service.InsertShippingByTotalRecord(new ShippingByTotalRecord
                {
                    ShippingMethodId = 1, StoreId = 2, CountryId = 3, StateProvinceId = 5, Zip = "80*", From = 50m, UsePercentage = true,
                    ShippingChargePercentage = 12.5m, BaseCharge = 1.25m, MaxCharge = 19.99m
                });
            }

            using (var scope = container.BeginLifetimeScope())
            {
                var service = scope.Resolve<IShippingByTotalService>();

                // A zip pattern wins over the catch-all record; subtotals match From and To inclusive.
                Assert.That(service.FindShippingByTotalRecord(1, 1, 3, 20m, 0, "10115")?.ShippingChargeAmount, Is.EqualTo(6.5m));
                Assert.That(service.FindShippingByTotalRecord(1, 1, 3, 49.99m, 0, " 20095 ")?.ShippingChargeAmount, Is.EqualTo(6.5m));
                Assert.That(service.FindShippingByTotalRecord(1, 1, 3, 0m, 0, null)?.ShippingChargeAmount, Is.EqualTo(4.95m));
                Assert.That(service.FindShippingByTotalRecord(1, 1, 3, 50m, 0, null), Is.Null);
                Assert.That(service.FindShippingByTotalRecord(2, 1, 3, 20m, 0, null), Is.Null);

                // Store 2, country 3 and state 5 only; no upper bound.
                var specific = service.FindShippingByTotalRecord(1, 2, 3, 100000m, 5, "80331");
                Assert.That(specific, Is.Not.Null);
                Assert.That((specific.UsePercentage, specific.ShippingChargePercentage, specific.BaseCharge, specific.MaxCharge, specific.To),
                    Is.EqualTo((true, 12.5m, 1.25m, (decimal?)19.99m, (decimal?)null)));
                Assert.That(service.FindShippingByTotalRecord(1, 2, 4, 100m, 5, "80331"), Is.Null);
                Assert.That(service.FindShippingByTotalRecord(1, 2, 3, 100m, 6, "80331"), Is.Null);

                Assert.That(service.GetShippingByTotalRecords(0, 2).TotalCount, Is.EqualTo(3));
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

            // Rows as 4.2 stored them: every nullable column both empty and set, and amounts with cents.
            legacy.Execute(@"
INSERT INTO ShippingByTotal (StoreId, CountryId, StateProvinceId, Zip, ShippingMethodId, [From], [To], UsePercentage, ShippingChargePercentage, ShippingChargeAmount, BaseCharge, MaxCharge)
VALUES (0, NULL, NULL, NULL, 1, 0, 49.99, 0, 0, 4.95, 0, NULL),
       (2, 81, 7, N'4*,50*', 3, 50, NULL, 1, 12.5, 0, 1.25, 19.99)");

            var schema = legacy.SchemaSnapshot();
            var history = History(legacy);

            var provider = new SqlServerDataProvider();
            using (var ctx = CreateContext(provider, legacy.ConnectionString))
            {
                Assert.DoesNotThrow(() => PluginDatabase.EnsureAtHead(ctx));
                Assert.That(PluginDatabase.Install(ctx), Is.False);
            }

            using (var container = BuildContainer(provider, legacy.ConnectionString))
            using (var scope = container.BeginLifetimeScope())
            {
                var service = scope.Resolve<IShippingByTotalService>();

                Assert.That(service.GetShippingByTotalRecords().AsEnumerable().Select(Describe), Is.EqualTo(new[]
                {
                    "0|||null|1|0|49.99|False|0|4.95|0|",
                    "2|81|7|4*,50*|3|50||True|12.5|0|1.25|19.99"
                }));

                Assert.That(service.FindShippingByTotalRecord(3, 2, 81, 60m, 7, "50667")?.MaxCharge, Is.EqualTo(19.99m));
                Assert.That(service.FindShippingByTotalRecord(3, 1, 81, 60m, 7, "50667"), Is.Null);
                Assert.That(service.FindShippingByTotalRecord(1, 1, 81, 10m, 7, null)?.ShippingChargeAmount, Is.EqualTo(4.95m));
            }

            Assert.That(legacy.SchemaSnapshot(), Is.EqualTo(schema));
            Assert.That(History(legacy), Is.EqualTo(history));

            using (var ctx = CreateContext(provider, legacy.ConnectionString))
            {
                PluginDatabase.Uninstall(ctx);
            }

            Assert.That(legacy.Scalar("SELECT OBJECT_ID('dbo.ShippingByTotal')"), Is.EqualTo(DBNull.Value));
            Assert.That(history.Count(x => x.EndsWith("|SmartStore.ShippingByTotal", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(History(legacy), Is.EqualTo(history.Where(x => !x.EndsWith("|SmartStore.ShippingByTotal", StringComparison.Ordinal))));
        }

        [Test]
        public void Reads_every_row_of_the_reference_shop()
        {
            var name = Environment.GetEnvironmentVariable(LegacyReferenceDatabaseTests.DatabaseVariable);
            if (string.IsNullOrWhiteSpace(name))
            {
                Assert.Ignore($"The legacy reference backup is not restored: restore a copy with .agents/restore-reference-db " +
                    $"and set {LegacyReferenceDatabaseTests.DatabaseVariable} to its name.");
            }

            using var legacy = LegacyDatabase.OpenExisting(name.Trim());

            var expected = new List<string>();
            using (var connection = legacy.OpenConnection())
            using (var command = new SqlCommand(
                "SELECT Id, StoreId, CountryId, StateProvinceId, Zip, ShippingMethodId, [From], [To], UsePercentage, ShippingChargePercentage, " +
                "ShippingChargeAmount, BaseCharge, MaxCharge FROM ShippingByTotal ORDER BY Id", connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    expected.Add(reader.GetInt32(0) + "|" + Describe(new ShippingByTotalRecord
                    {
                        StoreId = reader.GetInt32(1),
                        CountryId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        StateProvinceId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                        Zip = reader.IsDBNull(4) ? null : reader.GetString(4),
                        ShippingMethodId = reader.GetInt32(5),
                        From = reader.GetDecimal(6),
                        To = reader.IsDBNull(7) ? null : reader.GetDecimal(7),
                        UsePercentage = reader.GetBoolean(8),
                        ShippingChargePercentage = reader.GetDecimal(9),
                        ShippingChargeAmount = reader.GetDecimal(10),
                        BaseCharge = reader.GetDecimal(11),
                        MaxCharge = reader.IsDBNull(12) ? null : reader.GetDecimal(12)
                    }));
                }
            }

            using var ctx = CreateContext(new SqlServerDataProvider(), legacy.ConnectionString);
            Assert.DoesNotThrow(() => PluginDatabase.EnsureAtHead(ctx));
            Assert.That(ctx.Set<ShippingByTotalRecord>().OrderBy(x => x.Id).AsEnumerable().Select(x => x.Id + "|" + Describe(x)), Is.EqualTo(expected));
            TestContext.Progress.WriteLine($"Read {expected.Count} ShippingByTotal rows of {name}.");
        }

        private static ByTotalObjectContext CreateContext(IEfDataProvider provider, string connectionString)
        {
            return new ByTotalObjectContext(PluginObjectContext.CreateOptions<ByTotalObjectContext>(provider, connectionString));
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
            builder.RegisterInstance(Mock.Of<IStateProvinceService>());
            new DependencyRegistrar().Register(builder, null, true);
            return builder.Build();
        }

        private static string Describe(ShippingByTotalRecord x)
        {
            return string.Join("|", x.StoreId, x.CountryId, x.StateProvinceId, x.Zip ?? "null", x.ShippingMethodId, Amount(x.From), Amount(x.To), x.UsePercentage,
                Amount(x.ShippingChargePercentage), Amount(x.ShippingChargeAmount), Amount(x.BaseCharge), Amount(x.MaxCharge));

            static string Amount(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Column|type|nullable|max length|precision|scale of the 4.2 ShippingByTotal table, from Fixtures/legacy-columns.json,
        /// with the SQL Server types mapped to PostgreSQL's for <paramref name="postgres"/>.
        /// </summary>
        private static List<string> FixtureColumns(bool postgres)
        {
            var pgTypes = new Dictionary<string, string> { ["int"] = "integer", ["nvarchar"] = "character varying", ["decimal"] = "numeric", ["bit"] = "boolean" };

            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "legacy-columns.json")));
            return json.RootElement.GetProperty("tables").GetProperty("ShippingByTotal").GetProperty("columns").EnumerateObject()
                .Select(c =>
                {
                    var type = c.Value.GetProperty("type").GetString();
                    return string.Join("|", c.Name, postgres ? pgTypes[type] : type, c.Value.GetProperty("nullable").GetBoolean(),
                        Value(c.Value, "maxLength"), Value(c.Value, "precision"), Value(c.Value, "scale"));
                })
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();

            static string Value(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? "" : e.GetProperty(name).GetInt32().ToString();
        }

        /// <summary>
        /// The same lines for the installed table, from INFORMATION_SCHEMA on SQL Server and PostgreSQL.
        /// </summary>
        private static List<string> InstalledColumns(IEfDataProvider provider, string connectionString)
        {
            using var ctx = CreateContext(provider, connectionString);
            var connection = ctx.Database.GetDbConnection();
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH, NUMERIC_PRECISION, NUMERIC_SCALE
FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ShippingByTotal'";

            var lines = new List<string>();
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var isNumeric = reader.GetString(1) is "decimal" or "numeric";
                lines.Add(string.Join("|", reader.GetString(0), reader.GetString(1), reader.GetString(2) == "YES",
                    reader.IsDBNull(3) ? "" : Convert.ToInt32(reader.GetValue(3)).ToString(),
                    isNumeric ? Convert.ToInt32(reader.GetValue(4)).ToString() : "",
                    isNumeric ? Convert.ToInt32(reader.GetValue(5)).ToString() : ""));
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
