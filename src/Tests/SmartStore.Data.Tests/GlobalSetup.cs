using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;
using SmartStore.Core.Data;

namespace SmartStore.Data.Tests
{
    [SetUpFixture]
    public class GlobalSetup
    {
        [OneTimeSetUp]
        public void SetUp()
        {
            DataSettings.SetTestMode(true);

            // Skipped tests list no reason at dotnet test's default verbosity.
            if (string.IsNullOrEmpty(TestDatabase.ProviderName))
            {
                TestContext.Error.WriteLine("Skipping the database tests: " + TestDatabase.SkipReason);
            }
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            TestDatabase.DropShared();
        }
    }

    /// <summary>
    /// A database the tests create from the EF Core model and drop afterwards. SMARTSTORE_TEST_DB picks the provider
    /// (sqlserver | postgres), SMARTSTORE_TEST_SQLSERVER or SMARTSTORE_TEST_POSTGRES the server; without those,
    /// the orb's dev services from .agents/dev-services.env.
    /// </summary>
    public sealed class TestDatabase : IDisposable
    {
        public const string ProviderVariable = "SMARTSTORE_TEST_DB";

        private static TestDatabase _shared;

        private TestDatabase(IEfDataProvider provider, string connectionString, bool createSchema)
        {
            DataProvider = provider;
            ConnectionString = connectionString;

            if (createSchema)
            {
                using var ctx = CreateContext();
                ctx.Database.EnsureCreated();
            }
        }

        public static string ProviderName => Environment.GetEnvironmentVariable(ProviderVariable)?.Trim().ToLowerInvariant();

        public static string SkipReason => $"{ProviderVariable} is not set (sqlserver | postgres); database tests need a SQL Server or PostgreSQL connection.";

        /// <summary>
        /// The database all persistence tests of a run share. Dropped by <see cref="GlobalSetup"/>.
        /// </summary>
        public static TestDatabase Shared => _shared ??= Create();

        public IEfDataProvider DataProvider { get; }

        public string ConnectionString { get; }

        /// <summary>
        /// Creates a new database, for tests that need one to themselves; dispose it to drop it.
        /// With <paramref name="createSchema"/> false, only picks a new name and leaves creating the database to the test.
        /// Ignores the calling test or fixture when SMARTSTORE_TEST_DB is unset, so the reason shows in the test output.
        /// An unknown provider or an unreachable server fails.
        /// </summary>
        public static TestDatabase Create(bool createSchema = true)
        {
            if (string.IsNullOrEmpty(ProviderName))
            {
                Assert.Ignore(SkipReason);
            }

            var name = "SmartStoreDataTests_" + Guid.NewGuid().ToString("N")[..8];
            TestContext.Progress.WriteLine($"Creating {ProviderName} test database {name}.");

            switch (ProviderName)
            {
                case "sqlserver":
                    return new TestDatabase(new SqlServerDataProvider(), new SqlConnectionStringBuilder(GetServerConnectionString("SMARTSTORE_TEST_SQLSERVER"))
                    {
                        InitialCatalog = name
                    }.ConnectionString, createSchema);
                case "postgres":
                    return new TestDatabase(new PostgreSqlDataProvider(), new NpgsqlConnectionStringBuilder(GetServerConnectionString("SMARTSTORE_TEST_POSTGRES"))
                    {
                        Database = name.ToLowerInvariant()
                    }.ConnectionString, createSchema);
                default:
                    throw new InvalidOperationException($"{ProviderVariable}='{ProviderName}' is not supported. Use sqlserver or postgres.");
            }
        }

        public SmartObjectContext CreateContext()
        {
            var builder = new DbContextOptionsBuilder<SmartObjectContext>();
            DataProvider.ConfigureDbContext(builder, ConnectionString);
            return new SmartObjectContext(builder.Options);
        }

        public void Dispose()
        {
            SqlConnection.ClearAllPools();
            NpgsqlConnection.ClearAllPools();

            using var ctx = CreateContext();
            ctx.Database.EnsureDeleted();
        }

        internal static void DropShared()
        {
            _shared?.Dispose();
            _shared = null;
        }

        internal static string GetServerConnectionString(string variable)
        {
            var value = Environment.GetEnvironmentVariable(variable);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            var env = ReadDevServicesEnv()
                ?? throw new InvalidOperationException($"Set {variable}, or run the tests in a checkout with .agents/dev-services.env (see `amp orb services ensure`).");

            return ProviderName == "sqlserver"
                ? $"Server=localhost,{env["SQLSERVER_PORT"]};User Id=sa;Password={env["SQLSERVER_SA_PASSWORD"]};TrustServerCertificate=True"
                : $"Host=localhost;Port={env["POSTGRES_PORT"]};Username={env["POSTGRES_USER"]};Password={env["POSTGRES_PASSWORD"]};Database={env["POSTGRES_DB"]}";
        }

        private static Dictionary<string, string> ReadDevServicesEnv()
        {
            for (var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
            {
                var path = Path.Combine(dir.FullName, ".agents", "dev-services.env");
                if (File.Exists(path))
                {
                    return File.ReadAllLines(path)
                        .Select(x => x.Trim())
                        .Where(x => x.Length > 0 && !x.StartsWith('#') && x.Contains('='))
                        .Select(x => x.Split('=', 2))
                        .ToDictionary(x => x[0], x => x[1].Trim('"', '\''));
                }
            }

            return null;
        }
    }
}
