using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace SmartStore.Data.Tests.Legacy
{
    /// <summary>
    /// A SQL Server database with the schema of a 4.2 shop: created empty from Fixtures/legacy-schema.sqlserver.sql and
    /// legacy-migrationhistory.sql, or an existing one, such as a restored reference backup, that is never dropped.
    /// Existing shops are all on SQL Server, so on PostgreSQL the calling test is ignored.
    /// </summary>
    public sealed class LegacyDatabase : IDisposable
    {
        private readonly bool _drop;

        private LegacyDatabase(string connectionString, bool drop)
        {
            ConnectionString = connectionString;
            _drop = drop;
        }

        public string ConnectionString { get; }

        public string Name => new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;

        /// <summary>
        /// Creates an empty 4.2 database from the fixture scripts; dispose it to drop it.
        /// </summary>
        public static LegacyDatabase CreateFromFixture()
        {
            var name = "SmartStoreLegacy_" + Guid.NewGuid().ToString("N")[..8];
            var db = Open(name, drop: true);

            TestContext.Progress.WriteLine($"Creating legacy 4.2 test database {name} from the fixture.");
            using (var master = new SqlConnection(new SqlConnectionStringBuilder(db.ConnectionString) { InitialCatalog = "master" }.ConnectionString))
            {
                master.Open();
                db.Execute(master, $"CREATE DATABASE [{name}]");
            }

            using var connection = db.OpenConnection();
            foreach (var file in new[] { "legacy-schema.sqlserver.sql", "legacy-migrationhistory.sql" })
            {
                var script = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", file));
                foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline).Where(x => !string.IsNullOrWhiteSpace(x)))
                {
                    db.Execute(connection, batch);
                }
            }

            return db;
        }

        /// <summary>
        /// An existing database on the test server; disposing it leaves the database in place.
        /// </summary>
        public static LegacyDatabase OpenExisting(string name) => Open(name, drop: false);

        private static LegacyDatabase Open(string name, bool drop)
        {
            if (TestDatabase.ProviderName != "sqlserver")
            {
                Assert.Ignore(string.IsNullOrEmpty(TestDatabase.ProviderName)
                    ? TestDatabase.SkipReason
                    : "Existing 4.2 shops are SQL Server databases; the legacy schema tests run with SMARTSTORE_TEST_DB=sqlserver.");
            }

            var server = TestDatabase.GetServerConnectionString("SMARTSTORE_TEST_SQLSERVER");
            return new LegacyDatabase(new SqlConnectionStringBuilder(server) { InitialCatalog = name }.ConnectionString, drop);
        }

        /// <summary>
        /// Head MigrationId per ContextKey of the reference shop, from Fixtures/legacy-columns.json.
        /// </summary>
        public static IReadOnlyDictionary<string, string> FixtureHeads()
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "legacy-columns.json")));
            return json.RootElement.GetProperty("contexts").EnumerateObject()
                .ToDictionary(x => x.Name, x => x.Value.GetProperty("head").GetString());
        }

        public SmartObjectContext CreateContext()
        {
            var builder = new DbContextOptionsBuilder<SmartObjectContext>();
            new SqlServerDataProvider().ConfigureDbContext(builder, ConnectionString);
            return new SmartObjectContext(builder.Options);
        }

        public SqlConnection OpenConnection()
        {
            var connection = new SqlConnection(ConnectionString);
            connection.Open();
            return connection;
        }

        public void Execute(string sql)
        {
            using var connection = OpenConnection();
            Execute(connection, sql);
        }

        public object Scalar(string sql)
        {
            using var connection = OpenConnection();
            using var command = new SqlCommand(sql, connection);
            return command.ExecuteScalar();
        }

        /// <summary>
        /// Every user object of the database with its last DDL change, every column, index, foreign key and the hash of every
        /// procedure and function, one line each. Any DDL changes the result; inserting, updating and deleting rows does not.
        /// Procedure and function hashes ignore line ending style and leading and trailing blank lines.
        /// </summary>
        public List<string> SchemaSnapshot()
        {
            const string sql = @"
SELECT CONCAT('object|', SCHEMA_NAME(o.schema_id), '.', o.name, '|', o.type, '|', CONVERT(varchar(30), o.modify_date, 126))
FROM sys.objects o WHERE o.is_ms_shipped = 0
UNION ALL
SELECT CONCAT('column|', OBJECT_NAME(c.object_id), '.', c.name, '|', TYPE_NAME(c.user_type_id), '|', c.max_length, '|', c.precision, '|', c.scale,
    '|null=', c.is_nullable, '|identity=', c.is_identity, '|', c.collation_name COLLATE DATABASE_DEFAULT, '|', dc.definition COLLATE DATABASE_DEFAULT)
FROM sys.columns c JOIN sys.objects o ON o.object_id = c.object_id AND o.is_ms_shipped = 0 AND o.type = 'U'
LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
UNION ALL
SELECT CONCAT('index|', OBJECT_NAME(i.object_id), '.', i.name, '|', i.type_desc COLLATE DATABASE_DEFAULT, '|unique=', i.is_unique, '|pk=', i.is_primary_key, '|', i.filter_definition COLLATE DATABASE_DEFAULT, '|',
    (SELECT STRING_AGG(CONCAT(COL_NAME(ic.object_id, ic.column_id), IIF(ic.is_included_column = 1, '+', ''), IIF(ic.is_descending_key = 1, ' desc', '')), ',')
        WITHIN GROUP (ORDER BY ic.key_ordinal, ic.index_column_id)
     FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id))
FROM sys.indexes i JOIN sys.objects o ON o.object_id = i.object_id AND o.is_ms_shipped = 0 AND o.type = 'U'
WHERE i.type > 0
UNION ALL
SELECT CONCAT('fk|', fk.name, '|', OBJECT_NAME(fk.parent_object_id), '->', OBJECT_NAME(fk.referenced_object_id), '|', fk.delete_referential_action_desc COLLATE DATABASE_DEFAULT, '|', fk.update_referential_action_desc COLLATE DATABASE_DEFAULT, '|',
    (SELECT STRING_AGG(CONCAT(COL_NAME(fc.parent_object_id, fc.parent_column_id), '=', COL_NAME(fc.referenced_object_id, fc.referenced_column_id)), ',')
        WITHIN GROUP (ORDER BY fc.constraint_column_id)
     FROM sys.foreign_key_columns fc WHERE fc.constraint_object_id = fk.object_id))
FROM sys.foreign_keys fk
UNION ALL
SELECT CONCAT('module|', OBJECT_NAME(m.object_id), '|', CONVERT(varchar(64), HASHBYTES('SHA2_256', TRIM(CHAR(10) + CHAR(32) FROM REPLACE(m.definition, CHAR(13), ''))), 2))
FROM sys.sql_modules m JOIN sys.objects o ON o.object_id = m.object_id AND o.is_ms_shipped = 0";

            using var connection = OpenConnection();
            using var command = new SqlCommand(sql, connection);
            using var reader = command.ExecuteReader();

            var lines = new List<string>();
            while (reader.Read())
            {
                lines.Add(reader.GetString(0));
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        public void Dispose()
        {
            SqlConnection.ClearAllPools();
            if (!_drop)
            {
                return;
            }

            using var master = new SqlConnection(new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = "master" }.ConnectionString);
            master.Open();
            Execute(master, $"DROP DATABASE IF EXISTS [{Name}]");
        }

        private void Execute(SqlConnection connection, string sql)
        {
            using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
            command.ExecuteNonQuery();
        }
    }
}
