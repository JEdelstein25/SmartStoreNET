using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace SmartStore.Data
{
    public class PostgreSqlDataProvider : IEfDataProvider
    {
        public virtual void ConfigureDbContext(DbContextOptionsBuilder builder, string connectionString)
        {
            builder
                .UseNpgsql(connectionString, o => o.CommandTimeout(ObjectContextBase.CommandTimeoutInSeconds))
                // Some navigations, e.g. Product.SampleDownload, are not virtual and therefore never lazy-loaded, as in EF6.
                .UseLazyLoadingProxies(o => o.IgnoreNonVirtualNavigations());

            // Inline DateTime.UtcNow must compare with the timestamp without time zone columns.
            ((IDbContextOptionsBuilderInfrastructure)builder).AddOrUpdateExtension(new PostgreSqlUtcNowTranslator.OptionsExtension());
        }

        public virtual DbConnection CreateConnection(string connectionString)
        {
            return new NpgsqlConnection(connectionString);
        }

        /// <summary>
        /// The stored procedures in Sql/ are written for SQL Server; callers use their LINQ fallback on PostgreSQL.
        /// </summary>
        public bool StoredProceduresSupported => false;

        public DbParameter GetParameter()
        {
            return new NpgsqlParameter();
        }

        public string ProviderInvariantName => "Npgsql";
    }
}
