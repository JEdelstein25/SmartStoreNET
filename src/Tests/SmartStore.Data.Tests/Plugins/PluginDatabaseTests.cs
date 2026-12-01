using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Data.Setup;
using SmartStore.Data.Setup.Plugins;
using SmartStore.Data.Tests.Legacy;

namespace SmartStore.Data.Tests.Plugins
{
    [TestFixture]
    public class PluginDatabaseTests
    {
        private static readonly Type[] LegacyPluginContexts =
        {
            typeof(GoogleProductContext), typeof(ShippingByTotalContext), typeof(ShippingByWeightContext), typeof(TaxRateContext)
        };

        [Test]
        public void Install_into_a_core_only_database_creates_the_tables_once_and_uninstall_restores_the_core_schema()
        {
            using var db = TestDatabase.Create(createSchema: false);
            using (var ctx = db.CreateContext())
            {
                new InstallDatabaseInitializer().InitializeDatabase(ctx);
            }

            var coreSnapshot = Snapshot(db);
            var coreHistory = History(db);

            using (var ctx = Create<TestPluginContext>(db.DataProvider, db.ConnectionString))
            {
                Assert.That(PluginDatabase.Install(ctx), Is.True);
            }

            var installed = Snapshot(db);
            Assert.That(installed.Except(coreSnapshot).Count(x => x.Contains("TestPluginShipment")), Is.GreaterThan(0));
            Assert.That(coreSnapshot.Except(installed), Is.Empty, "The install changed the core schema.");
            Assert.That(CountForeignKeys(db, "TestPluginShipmentItem"), Is.EqualTo(1));

            if (db.DataProvider is SqlServerDataProvider)
            {
                Assert.That(History(db), Is.EqualTo(coreHistory.Append("202612011200000_Initial|SmartStore.DataTestsPlugin|6.4.4").OrderBy(x => x, StringComparer.Ordinal)));
            }
            else
            {
                Assert.That(coreHistory, Is.Empty);
            }

            // An entity graph saves and loads; text compares without case and DateTime.UtcNow inline compares with saved UTC values.
            var name = "Shipment-" + Guid.NewGuid().ToString("N")[..8];
            using (var ctx = Create<TestPluginContext>(db.DataProvider, db.ConnectionString))
            {
                var shipment = new TestPluginShipment { Name = name, StoreId = 1, CreatedOnUtc = DateTime.UtcNow.AddMinutes(-1) };
                shipment.Items.Add(new TestPluginShipmentItem { Sku = "A-1", Weight = 1.2345m });
                shipment.Items.Add(new TestPluginShipmentItem { Sku = "B-2", Weight = 2m });
                ctx.Set<TestPluginShipment>().Add(shipment);
                ctx.SaveChanges();
            }

            using (var ctx = Create<TestPluginContext>(db.DataProvider, db.ConnectionString))
            {
                var query = ctx.Set<TestPluginShipment>().Where(x => x.Name == name.ToUpperInvariant() && x.CreatedOnUtc < DateTime.UtcNow);
                var loaded = query.Single();
                Assert.That(loaded.Items.OrderBy(x => x.Sku).Select(x => (x.Sku, x.Weight)), Is.EqualTo(new[] { ("A-1", 1.2345m), ("B-2", 2m) }));
                Assert.That(ctx.Set<TestPluginShipment>().Count(x => x.Name == name && x.CreatedOnUtc > DateTime.UtcNow), Is.EqualTo(0));

                if (ctx.Database.IsNpgsql())
                {
                    Assert.That(query.ToQueryString(), Does.Contain("now() AT TIME ZONE 'UTC'"));
                }
            }

            // A second install changes nothing.
            using (var ctx = Create<TestPluginContext>(db.DataProvider, db.ConnectionString))
            {
                Assert.That(PluginDatabase.Install(ctx), Is.False);
            }

            Assert.That(Snapshot(db), Is.EqualTo(installed));

            using (var ctx = Create<TestPluginContext>(db.DataProvider, db.ConnectionString))
            {
                PluginDatabase.Uninstall(ctx);
            }

            Assert.That(Snapshot(db), Is.EqualTo(coreSnapshot));
            Assert.That(History(db), Is.EqualTo(coreHistory));
        }

        [Test]
        public void Install_into_a_core_only_database_creates_every_legacy_plugin_table()
        {
            using var db = TestDatabase.Create(createSchema: false);
            using (var ctx = db.CreateContext())
            {
                new InstallDatabaseInitializer().InitializeDatabase(ctx);
            }

            var coreSnapshot = Snapshot(db);

            // On PostgreSQL the plugins' index names must not collide with the core's, and the collation must not be created again.
            foreach (var type in LegacyPluginContexts)
            {
                using var ctx = Create(type, db.DataProvider, db.ConnectionString);
                Assert.That(PluginDatabase.Install(ctx), Is.True, type.Name);
            }

            using (var ctx = Create<TaxRateContext>(db.DataProvider, db.ConnectionString))
            {
                ctx.Set<TaxRateRecord>().Add(new TaxRateRecord { TaxCategoryId = 1, CountryId = 2, StateProvinceId = 3, Zip = "10115", Percentage = 7.5m });
                ctx.SaveChanges();
            }

            using (var ctx = Create<TaxRateContext>(db.DataProvider, db.ConnectionString))
            {
                Assert.That(ctx.Set<TaxRateRecord>().Single().Percentage, Is.EqualTo(7.5m));
            }

            foreach (var type in LegacyPluginContexts)
            {
                using var ctx = Create(type, db.DataProvider, db.ConnectionString);
                PluginDatabase.Uninstall(ctx);
            }

            Assert.That(Snapshot(db), Is.EqualTo(coreSnapshot));
        }

        [Test]
        public void Installed_plugin_tables_match_the_4_2_schema()
        {
            RequireSqlServer();

            using var db = TestDatabase.Create(createSchema: false);
            using (var ctx = db.CreateContext())
            {
                new InstallDatabaseInitializer().InitializeDatabase(ctx);
            }

            foreach (var type in LegacyPluginContexts)
            {
                using var ctx = Create(type, db.DataProvider, db.ConnectionString);
                PluginDatabase.Install(ctx);
            }

            var tables = new[] { "GoogleProduct", "ShippingByTotal", "ShippingByWeight", "TaxRate" };
            var expected = FixtureTableLines(tables);
            var actual = DatabaseTableLines(db.ConnectionString, tables);

            Assert.That(expected.Count(x => x.StartsWith("index|", StringComparison.Ordinal)), Is.EqualTo(3));
            Assert.That(actual, Is.EqualTo(expected),
                "Missing:\n" + string.Join("\n", expected.Except(actual)) + "\nExtra:\n" + string.Join("\n", actual.Except(expected)));

            var heads = LegacyDatabase.FixtureHeads();
            using var connection = new SqlConnection(db.ConnectionString);
            foreach (var type in LegacyPluginContexts)
            {
                using var ctx = Create(type, db.DataProvider, db.ConnectionString);
                Assert.That(LegacySchemaCheck.ReadHead(connection, ctx.ContextKey), Is.EqualTo(heads[ctx.ContextKey]), ctx.ContextKey);
            }
        }

        [Test]
        public void Install_into_a_4_2_shop_with_the_plugins_installed_changes_nothing()
        {
            using var legacy = LegacyDatabase.CreateFromFixture();
            AssertInstallChangesNothing(legacy);
        }

        [Test]
        public void Install_into_the_reference_shop_changes_nothing()
        {
            var name = Environment.GetEnvironmentVariable(LegacyReferenceDatabaseTests.DatabaseVariable);
            if (string.IsNullOrWhiteSpace(name))
            {
                Assert.Ignore($"The legacy reference backup (SmartStore.bak from the legacy-reference workflow) is not restored: " +
                    $"restore a copy with .agents/restore-reference-db and set {LegacyReferenceDatabaseTests.DatabaseVariable} to its name.");
            }

            using var legacy = LegacyDatabase.OpenExisting(name.Trim());
            AssertInstallChangesNothing(legacy);
        }

        [Test]
        public void Uninstall_drops_only_the_plugins_tables_and_history_rows()
        {
            using var legacy = LegacyDatabase.CreateFromFixture();
            var before = legacy.SchemaSnapshot();
            var history = LegacyHistory(legacy.ConnectionString);

            using (var ctx = Create<ShippingByWeightContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                PluginDatabase.Uninstall(ctx);
            }

            // SQL Server names the default constraints of ShippingByWeight's columns DF__ShippingB__...
            Assert.That(legacy.SchemaSnapshot(), Is.EqualTo(before.Where(x => !x.Contains("ShippingByWeight") && !x.StartsWith("object|dbo.DF__ShippingB__", StringComparison.Ordinal))));
            Assert.That(before.Count(x => x.Contains("ShippingByWeight")), Is.GreaterThan(0));
            Assert.That(LegacyHistory(legacy.ConnectionString), Is.EqualTo(history.Where(x => !x.Contains("|SmartStore.ShippingByWeight|"))));
            Assert.That(history.Count(x => x.Contains("|SmartStore.ShippingByWeight|")), Is.EqualTo(3));
        }

        [Test]
        public void Startup_check_refuses_an_older_plugin_schema_and_install_writes_nothing()
        {
            using var legacy = LegacyDatabase.CreateFromFixture();
            legacy.Execute("DELETE FROM __MigrationHistory WHERE ContextKey = 'SmartStore.ShippingByWeight' AND MigrationId = '201506290747117_ZipCode'");
            legacy.Execute("DROP TABLE ShippingByWeight");
            var before = legacy.SchemaSnapshot();

            using (var ctx = Create<ShippingByWeightContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                var ex = Assert.Throws<LegacySchemaException>(() => PluginDatabase.EnsureAtHead(ctx));
                Assert.That(ex.ContextKey, Is.EqualTo("SmartStore.ShippingByWeight"));
                Assert.That(ex.ActualHead, Is.EqualTo("201406041606037_SmallQuantitySurcharge"));
                Assert.That(ex.Message, Does.Contain("Upgrade the shop with the old SmartStoreNET 4.2 release first"));

                Assert.Throws<LegacySchemaException>(() => PluginDatabase.Install(ctx));
            }

            Assert.That(legacy.SchemaSnapshot(), Is.EqualTo(before));

            // A plugin the shop never installed has no rows and passes.
            using (var ctx = Create<TestPluginContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                Assert.DoesNotThrow(() => PluginDatabase.EnsureAtHead(ctx));
            }
        }

        [Test]
        public void A_plugin_context_must_not_map_core_entities()
        {
            var options = PluginObjectContext.CreateOptions<CoreMappingContext>(new SqlServerDataProvider(), "Server=localhost;Database=none");
            using var ctx = new CoreMappingContext(options);

            var ex = Assert.Throws<InvalidOperationException>(() => PluginDatabase.Install(ctx));
            Assert.That(ex.Message, Does.Contain("maps the core entity"));
        }

        private static void AssertInstallChangesNothing(LegacyDatabase legacy)
        {
            var before = legacy.SchemaSnapshot();
            var history = LegacyHistory(legacy.ConnectionString);

            foreach (var type in LegacyPluginContexts)
            {
                using var ctx = Create(type, new SqlServerDataProvider(), legacy.ConnectionString);
                Assert.DoesNotThrow(() => PluginDatabase.EnsureAtHead(ctx), type.Name);
                Assert.That(PluginDatabase.Install(ctx), Is.False, type.Name);
            }

            // The models read the 4.2 tables.
            using (var ctx = Create<GoogleProductContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                Assert.That(() => ctx.Set<GoogleProductRecord>().ToList(), Throws.Nothing);
            }

            using (var ctx = Create<ShippingByTotalContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                Assert.That(() => ctx.Set<ShippingByTotalRecord>().ToList(), Throws.Nothing);
            }

            using (var ctx = Create<ShippingByWeightContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                Assert.That(() => ctx.Set<ShippingByWeightRecord>().ToList(), Throws.Nothing);
            }

            using (var ctx = Create<TaxRateContext>(new SqlServerDataProvider(), legacy.ConnectionString))
            {
                Assert.That(() => ctx.Set<TaxRateRecord>().ToList(), Throws.Nothing);
            }

            Assert.That(legacy.SchemaSnapshot(), Is.EqualTo(before));
            Assert.That(LegacyHistory(legacy.ConnectionString), Is.EqualTo(history));
        }

        private static TContext Create<TContext>(IEfDataProvider provider, string connectionString)
            where TContext : PluginObjectContext
        {
            return (TContext)Create(typeof(TContext), provider, connectionString);
        }

        private static PluginObjectContext Create(Type type, IEfDataProvider provider, string connectionString)
        {
            var options = typeof(PluginObjectContext).GetMethod(nameof(PluginObjectContext.CreateOptions))
                .MakeGenericMethod(type)
                .Invoke(null, new object[] { provider, connectionString });
            return (PluginObjectContext)Activator.CreateInstance(type, options);
        }

        private static void RequireSqlServer()
        {
            if (TestDatabase.ProviderName != "sqlserver")
            {
                Assert.Ignore(string.IsNullOrEmpty(TestDatabase.ProviderName)
                    ? TestDatabase.SkipReason
                    : "The 4.2 schema is a SQL Server schema; runs with SMARTSTORE_TEST_DB=sqlserver.");
            }
        }

        /// <summary>
        /// Every table, column, index and constraint: <see cref="LegacyDatabase.SchemaSnapshot"/> on SQL Server, the catalog on PostgreSQL.
        /// </summary>
        private static List<string> Snapshot(TestDatabase db)
        {
            if (db.DataProvider is SqlServerDataProvider)
            {
                using var existing = LegacyDatabase.OpenExisting(new SqlConnectionStringBuilder(db.ConnectionString).InitialCatalog);
                return existing.SchemaSnapshot();
            }

            return Query(db, @"
SELECT concat('column|', table_name, '.', column_name, '|', data_type, '|', is_nullable, '|', character_maximum_length, '|',
    numeric_precision, '|', numeric_scale, '|', collation_name, '|', column_default)
FROM information_schema.columns WHERE table_schema = current_schema()
UNION ALL
SELECT concat('index|', tablename, '|', indexname, '|', indexdef) FROM pg_indexes WHERE schemaname = current_schema()
UNION ALL
SELECT concat('constraint|', conrelid::regclass, '|', conname, '|', pg_get_constraintdef(oid)) FROM pg_constraint
WHERE connamespace = current_schema()::regnamespace
UNION ALL
SELECT concat('collation|', collname, '|', colllocale) FROM pg_collation WHERE collnamespace = current_schema()::regnamespace");
        }

        /// <summary>
        /// __MigrationHistory rows as MigrationId|ContextKey|ProductVersion; none on PostgreSQL.
        /// </summary>
        private static List<string> History(TestDatabase db)
        {
            return db.DataProvider is SqlServerDataProvider ? LegacyHistory(db.ConnectionString) : new List<string>();
        }

        private static List<string> LegacyHistory(string connectionString)
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();
            using var command = new SqlCommand("SELECT CONCAT(MigrationId, '|', ContextKey, '|', ProductVersion) FROM __MigrationHistory", connection);
            using var reader = command.ExecuteReader();

            var rows = new List<string>();
            while (reader.Read())
            {
                rows.Add(reader.GetString(0));
            }

            rows.Sort(StringComparer.Ordinal);
            return rows;
        }

        private static int CountForeignKeys(TestDatabase db, string table)
        {
            using var ctx = db.CreateContext();
            return ctx.Database.SqlQueryRaw<int>(
                "SELECT CAST(COUNT(*) AS int) AS \"Value\" FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS WHERE CONSTRAINT_TYPE = 'FOREIGN KEY' AND TABLE_NAME = {0}",
                table).Single();
        }

        private static List<string> Query(TestDatabase db, string sql)
        {
            using var ctx = db.CreateContext();
            var connection = ctx.Database.GetDbConnection();
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            using var reader = command.ExecuteReader();

            var lines = new List<string>();
            while (reader.Read())
            {
                lines.Add(reader.GetString(0));
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        /// <summary>
        /// The columns, primary key, indexes and foreign keys of <paramref name="tables"/> as Fixtures/legacy-columns.json records them,
        /// one line each. A datetime default is only "set": 4.2 stored the time the plugin's migration ran.
        /// </summary>
        private static List<string> FixtureTableLines(IEnumerable<string> tables)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "legacy-columns.json")));
            var all = json.RootElement.GetProperty("tables");
            var lines = new List<string>();

            foreach (var table in tables)
            {
                var t = all.GetProperty(table);
                foreach (var c in t.GetProperty("columns").EnumerateObject())
                {
                    var v = c.Value;
                    lines.Add(ColumnLine(table, c.Name, v.GetProperty("type").GetString(), v.GetProperty("nullable").GetBoolean(), Int(v, "maxLength"),
                        Int(v, "precision"), Int(v, "scale"), v.GetProperty("identity").GetBoolean(), v.GetProperty("default").GetString()));
                }

                var pk = t.GetProperty("primaryKey");
                lines.Add($"pk|{table}|{pk.GetProperty("name").GetString()}|{Join(pk.GetProperty("columns"))}|{pk.GetProperty("clustered").GetBoolean()}");

                foreach (var i in t.GetProperty("indexes").EnumerateObject())
                {
                    var v = i.Value;
                    lines.Add($"index|{table}|{i.Name}|{Join(v.GetProperty("columns"))}|{v.GetProperty("unique").GetBoolean()}|{v.GetProperty("clustered").GetBoolean()}|{Join(v.GetProperty("include"))}|{v.GetProperty("filter").GetString()}");
                }

                foreach (var fk in t.GetProperty("foreignKeys").EnumerateObject())
                {
                    var v = fk.Value;
                    lines.Add($"fk|{table}|{fk.Name}|{Join(v.GetProperty("columns"))}|{v.GetProperty("referencedTable").GetString()}|{Join(v.GetProperty("referencedColumns"))}|{v.GetProperty("onDelete").GetString()}|{v.GetProperty("onUpdate").GetString()}");
                }
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;

            static int? Int(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? null : e.GetProperty(name).GetInt32();
            static string Join(JsonElement array) => string.Join(",", array.EnumerateArray().Select(x => x.GetString()));
        }

        /// <summary>
        /// The same lines as <see cref="FixtureTableLines"/>, read from a SQL Server database the way Fixtures/extract-legacy-schema.py reads them.
        /// </summary>
        private static List<string> DatabaseTableLines(string connectionString, string[] tables)
        {
            var names = string.Join(", ", tables.Select(x => $"'{x}'"));
            var sql = $@"
SELECT 'c', t.name COLLATE DATABASE_DEFAULT, c.name COLLATE DATABASE_DEFAULT, ty.name COLLATE DATABASE_DEFAULT, c.is_nullable, c.max_length, c.precision, c.scale, c.is_identity, dc.definition COLLATE DATABASE_DEFAULT, NULL, NULL, NULL
FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id JOIN sys.types ty ON ty.user_type_id = c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
WHERE t.name IN ({names})
UNION ALL
SELECT 'i', t.name COLLATE DATABASE_DEFAULT, i.name COLLATE DATABASE_DEFAULT, i.type_desc COLLATE DATABASE_DEFAULT, i.is_unique, i.is_primary_key, NULL, NULL, NULL, i.filter_definition COLLATE DATABASE_DEFAULT,
    (SELECT STRING_AGG(CONCAT(c.name, IIF(ic.is_descending_key = 1, ' DESC', '')), ',') WITHIN GROUP (ORDER BY ic.key_ordinal, c.name)
     FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
     WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0) COLLATE DATABASE_DEFAULT,
    (SELECT STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY c.name)
     FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
     WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 1) COLLATE DATABASE_DEFAULT, NULL
FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
WHERE t.name IN ({names}) AND i.type > 0
UNION ALL
SELECT 'f', OBJECT_NAME(fk.parent_object_id) COLLATE DATABASE_DEFAULT, fk.name COLLATE DATABASE_DEFAULT, OBJECT_NAME(fk.referenced_object_id) COLLATE DATABASE_DEFAULT, NULL, NULL, NULL, NULL, NULL,
    fk.delete_referential_action_desc COLLATE DATABASE_DEFAULT, fk.update_referential_action_desc COLLATE DATABASE_DEFAULT,
    (SELECT STRING_AGG(COL_NAME(fc.parent_object_id, fc.parent_column_id), ',') WITHIN GROUP (ORDER BY fc.constraint_column_id)
     FROM sys.foreign_key_columns fc WHERE fc.constraint_object_id = fk.object_id) COLLATE DATABASE_DEFAULT,
    (SELECT STRING_AGG(COL_NAME(fc.referenced_object_id, fc.referenced_column_id), ',') WITHIN GROUP (ORDER BY fc.constraint_column_id)
     FROM sys.foreign_key_columns fc WHERE fc.constraint_object_id = fk.object_id) COLLATE DATABASE_DEFAULT
FROM sys.foreign_keys fk WHERE OBJECT_NAME(fk.parent_object_id) IN ({names})";

            using var connection = new SqlConnection(connectionString);
            connection.Open();
            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            var lines = new List<string>();
            while (reader.Read())
            {
                string S(int i) => reader.IsDBNull(i) ? null : Convert.ToString(reader.GetValue(i));
                int Int(int i) => Convert.ToInt32(reader.GetValue(i));
                bool Bool(int i) => Convert.ToBoolean(reader.GetValue(i));
                var table = reader.GetString(1);
                switch (reader.GetString(0))
                {
                    case "c":
                        var type = reader.GetString(3);
                        int? maxLength = type is "nvarchar" or "nchar" or "varchar" or "char" or "varbinary" or "binary"
                            ? (Int(5) == -1 ? -1 : Int(5) / (type is "nvarchar" or "nchar" ? 2 : 1))
                            : null;
                        int? precision = type is "decimal" or "numeric" ? Int(6) : null;
                        int? scale = type is "decimal" or "numeric" or "datetime2" or "time" or "datetimeoffset" ? Int(7) : null;
                        lines.Add(ColumnLine(table, reader.GetString(2), type, Bool(4), maxLength, precision, scale, Bool(8), S(9)));
                        break;
                    case "i":
                        var clustered = reader.GetString(3) == "CLUSTERED";
                        lines.Add(Bool(5)
                            ? $"pk|{table}|{reader.GetString(2)}|{S(10)}|{clustered}"
                            : $"index|{table}|{reader.GetString(2)}|{S(10)}|{Bool(4)}|{clustered}|{S(11)}|{S(9)}");
                        break;
                    default:
                        lines.Add($"fk|{table}|{reader.GetString(2)}|{S(11)}|{reader.GetString(3)}|{S(12)}|{S(9)}|{S(10)}");
                        break;
                }
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        private static string ColumnLine(string table, string column, string type, bool nullable, int? maxLength, int? precision, int? scale, bool identity, string defaultSql)
        {
            if (type == "datetime" && defaultSql != null)
            {
                defaultSql = "(set)";
            }

            return $"column|{table}.{column}|{type}|null={nullable}|{maxLength}|{precision}|{scale}|identity={identity}|{defaultSql}";
        }

        private class CoreMappingContext : PluginObjectContext
        {
            public CoreMappingContext(DbContextOptions<CoreMappingContext> options) : base(options) { }

            public override string ContextKey => "SmartStore.DataTestsCoreMapping";

            public override string HeadMigrationId => "202612011200000_Initial";

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Core.Domain.Stores.Store>().ToTable("Store");
                base.OnModelCreating(modelBuilder);
            }
        }
    }
}
