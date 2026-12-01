using System;
using System.IO;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;

namespace SmartStore.Data.Tests.Utilities
{
    /// <summary>
    /// A fresh SQL Server or PostgreSQL database for the Utilities tests, with the provider from SMARTSTORE_TEST_DB
    /// (sqlserver | postgres) and the server from SMARTSTORE_TEST_SQLSERVER / SMARTSTORE_TEST_POSTGRES,
    /// else from .agents/dev-services.env. Tests are skipped when SMARTSTORE_TEST_DB is unset.
    /// </summary>
    /// <remarks>
    /// Stands in for #114's TestDatabase until that is on 4.x; uses the same variables.
    /// </remarks>
    internal sealed class UtilitiesTestDatabase : IDisposable
    {
        private readonly string _connectionString;

        private UtilitiesTestDatabase(IEfDataProvider provider, string connectionString)
        {
            DataProvider = provider;
            _connectionString = connectionString;

            using var ctx = CreateContext();
            ctx.Database.EnsureDeleted();
            ctx.Database.EnsureCreated();
        }

        public IEfDataProvider DataProvider { get; }

        public string ConnectionString => _connectionString;

        public static UtilitiesTestDatabase Create()
        {
            var name = "SmartStoreUtilitiesTests_" + Guid.NewGuid().ToString("N").Substring(0, 8);

            switch (Environment.GetEnvironmentVariable("SMARTSTORE_TEST_DB")?.Trim().ToLowerInvariant())
            {
                case null:
                case "":
                    Assert.Ignore("SMARTSTORE_TEST_DB is not set (sqlserver | postgres).");
                    return null;
                case "sqlserver":
                    var sql = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SMARTSTORE_TEST_SQLSERVER") ?? DevServiceSqlServer())
                    {
                        InitialCatalog = name
                    };
                    return new UtilitiesTestDatabase(new SqlServerDataProvider(), sql.ConnectionString);
                case "postgres":
                    var pg = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SMARTSTORE_TEST_POSTGRES") ?? DevServicePostgres())
                    {
                        Database = name.ToLowerInvariant()
                    };
                    return new UtilitiesTestDatabase(new PostgreSqlDataProvider(), pg.ConnectionString);
                default:
                    throw new InvalidOperationException("SMARTSTORE_TEST_DB must be sqlserver or postgres.");
            }
        }

        public SmartObjectContext CreateContext()
        {
            var builder = new DbContextOptionsBuilder<SmartObjectContext>();
            DataProvider.ConfigureDbContext(builder, _connectionString);
            return new SmartObjectContext(builder.Options);
        }

        public void Dispose()
        {
            SqlConnection.ClearAllPools();
            NpgsqlConnection.ClearAllPools();

            using var ctx = CreateContext();
            ctx.Database.EnsureDeleted();
        }

        private static string DevServiceSqlServer()
        {
            var env = ReadDevServicesEnv();
            return $"Server=localhost,{env("SQLSERVER_PORT")};User ID=sa;Password={env("SQLSERVER_SA_PASSWORD")};TrustServerCertificate=True";
        }

        private static string DevServicePostgres()
        {
            var env = ReadDevServicesEnv();
            return $"Host=localhost;Port={env("POSTGRES_PORT")};Username={env("POSTGRES_USER")};Password={env("POSTGRES_PASSWORD")};Database={env("POSTGRES_DB")}";
        }

        private static Func<string, string> ReadDevServicesEnv()
        {
            for (var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
            {
                var path = Path.Combine(dir.FullName, ".agents", "dev-services.env");
                if (File.Exists(path))
                {
                    var values = File.ReadAllLines(path)
                        .Select(x => x.Trim())
                        .Where(x => x.Length > 0 && !x.StartsWith("#") && x.Contains('='))
                        .ToDictionary(x => x.Substring(0, x.IndexOf('=')), x => x.Substring(x.IndexOf('=') + 1).Trim('"', '\''));

                    return key => values[key];
                }
            }

            throw new InvalidOperationException("Set SMARTSTORE_TEST_SQLSERVER or SMARTSTORE_TEST_POSTGRES, or run inside the repository where .agents/dev-services.env exists.");
        }
    }
}
