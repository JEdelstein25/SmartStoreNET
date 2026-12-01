using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using SmartStore.Data.Mapping.Conventions;

namespace SmartStore.Data
{
    /// <summary>
    /// Base of SmartStore's EF Core contexts. Builds models that match the schema EF6 created for SmartStoreNET 4.x
    /// on SQL Server, and the same PascalCase schema on PostgreSQL.
    /// </summary>
    /// <remarks>
    /// The EF6 IDbContext implementation in ObjectContextBase.IDbContext.cs and ObjectContextBase.SaveChanges.cs is not compiled yet;
    /// #113 ports it onto this class.
    /// </remarks>
    public abstract partial class ObjectContextBase : DbContext
    {
        protected ObjectContextBase(DbContextOptions options)
            : base(options)
        {
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // EF6 mapped DateTime to SQL Server datetime and unconfigured decimals to decimal(18,2).
            // LegacySchemaConvention gives unconfigured strings EF6's nvarchar(4000).
            // PostgreSQL gets timestamp without time zone, which, like datetime, keeps the value's Kind out of the database.
            if (Database.IsNpgsql())
            {
                configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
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
                configurationBuilder.Conventions.Add(_ => new PostgreSqlNamingConvention());
            }
        }
    }
}
