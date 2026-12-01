using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartStore.Data.Mapping.Conventions;

namespace SmartStore.Data
{
    /// <summary>
    /// Base of SmartStore's EF Core contexts. Builds models that match the schema EF6 created for SmartStoreNET 4.x
    /// on SQL Server, and the same PascalCase schema on PostgreSQL.
    /// </summary>
    /// <remarks>
    /// IDbContext is implemented in ObjectContextBase.IDbContext.cs, the save-hook pipeline in ObjectContextBase.SaveChanges.cs.
    /// Connection, provider, command timeout and lazy-loading proxies come from the options (see <see cref="IEfDataProvider"/>).
    /// </remarks>
    public abstract partial class ObjectContextBase : DbContext
    {
        /// <summary>
        /// The ICU collation of every text column on PostgreSQL, so that equality, LIKE (PostgreSQL 18+) and unique indexes
        /// ignore case as with SQL Server's default collation (decision #128). Accents still count, as on SQL Server.
        /// </summary>
        public const string PostgreSqlCaseInsensitiveCollation = "case_insensitive";

        protected ObjectContextBase(DbContextOptions options)
            : base(options)
        {
            // Read by IMergedData through IsDetectingChanges().
            ChangeTracker.DetectingAllChanges += (s, e) => _isDetectingChanges = true;
            ChangeTracker.DetectedAllChanges += (s, e) => _isDetectingChanges = false;
        }

        /// <summary>
        /// Whether every index is named IX_{Table}_{Name} on PostgreSQL, where index names are unique per schema. Plugin contexts
        /// set it because their models cannot see the core's index names; see <see cref="PostgreSqlNamingConvention"/>.
        /// </summary>
        protected virtual bool QualifyAllPostgreSqlIndexNames => false;

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // EF6 mapped DateTime to SQL Server datetime and unconfigured decimals to decimal(18,2).
            // LegacySchemaConvention gives unconfigured strings EF6's nvarchar(4000).
            // PostgreSQL gets timestamp without time zone, which, like datetime, keeps the value's Kind out of the database.
            if (Database.IsNpgsql())
            {
                // Npgsql refuses Kind=Utc for timestamp without time zone, and the app passes DateTime.UtcNow everywhere.
                // The converter stores the value as is with Kind=Unspecified and reads it back as Unspecified, like datetime.
                // It also covers LINQ parameters compared with these columns; raw SQL parameters must use SpecifyKind themselves.
                configurationBuilder.Properties<DateTime>()
                    .HaveColumnType("timestamp without time zone")
                    .HaveConversion<UnspecifiedKindConverter>();
                configurationBuilder.Properties<string>().UseCollation(PostgreSqlCaseInsensitiveCollation);
            }
            else
            {
                configurationBuilder.Properties<DateTime>().HaveColumnType("datetime");
            }

            configurationBuilder.Properties<decimal>().HavePrecision(18, 2);

            // LegacySchemaConvention creates EF6's foreign key indexes instead.
            configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));
            // EF6 did not filter unique indexes on nullable columns.
            configurationBuilder.Conventions.Remove(typeof(SqlServerIndexConvention));
            configurationBuilder.Conventions.Add(_ => new LegacySchemaConvention());

            if (Database.IsNpgsql())
            {
                configurationBuilder.Conventions.Add(_ => new PostgreSqlNamingConvention(QualifyAllPostgreSqlIndexNames));
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            if (Database.IsNpgsql())
            {
                modelBuilder.HasCollation(PostgreSqlCaseInsensitiveCollation, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
            }

            base.OnModelCreating(modelBuilder);
        }

        private sealed class UnspecifiedKindConverter : ValueConverter<DateTime, DateTime>
        {
            public UnspecifiedKindConverter()
                : base(
                    v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
                    v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified))
            {
            }
        }
    }
}
