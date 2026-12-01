using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using SmartStore.Core.Data;

namespace SmartStore.Data.Setup
{
    /// <summary>
    /// Creates the database of a new shop from <see cref="SmartObjectContext"/>'s model and seeds it with <see cref="DataSeeders"/>.
    /// On SQL Server the result has the schema of a SmartStoreNET 4.2 install, including its __MigrationHistory head row,
    /// so that new and upgraded shops are indistinguishable. There are no migrations: the schema comes from the model.
    /// </summary>
    public class InstallDatabaseInitializer
    {
        /// <summary>
        /// The 4.2 EF6 version that wrote the head row of a legacy shop.
        /// </summary>
        private const string LegacyProductVersion = "6.4.4";

        public IEnumerable<IDataSeeder<SmartObjectContext>> DataSeeders { get; set; }

        public virtual void InitializeDatabase(SmartObjectContext context)
        {
            Guard.NotNull(context, nameof(context));

            var isSqlServer = context.Database.IsSqlServer();

            // PostgreSQL gets no stored procedures: StoredProcedures.sql is T-SQL, and callers fall back to LINQ there.
            CreateTables(context, isSqlServer ? ReadSqlResource("StoredProcedures.sql") : null);

            if (isSqlServer)
            {
                // PostgreSQL databases never had EF6 migrations, so they get no history (decision #129).
                WriteLegacyHead(context, LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId);
            }

            DataSeeders?.Each(x => x.Seed(context));
        }

        /// <summary>
        /// Creates the database if it does not exist yet, then the tables of <paramref name="context"/>'s model, then runs
        /// <paramref name="providerSql"/>, one batch per item. Fails when the model's tables already exist.
        /// On SQL Server, keys and indexes get the names EF6 gave them (see <see cref="GetLegacySqlServerNamesSql"/>).
        /// Works for any context derived from <see cref="ObjectContextBase"/>, such as a plugin's.
        /// </summary>
        public static void CreateTables(DbContext context, IEnumerable<string> providerSql = null)
        {
            Guard.NotNull(context, nameof(context));

            var creator = context.GetService<IRelationalDatabaseCreator>();
            if (!creator.Exists())
            {
                creator.Create();
            }

            creator.CreateTables();

            var batches = context.Database.IsSqlServer()
                ? GetLegacySqlServerNamesSql(context.Model).Concat(providerSql ?? Enumerable.Empty<string>())
                : providerSql ?? Enumerable.Empty<string>();

            foreach (var sql in batches.Where(x => x.HasValue()))
            {
                context.Database.ExecuteSqlRaw(sql);
            }
        }

        /// <summary>
        /// Records <paramref name="migrationId"/> as the head EF6 migration of <paramref name="contextKey"/> in __MigrationHistory,
        /// creating the table as EF6 did if it is missing, so that <see cref="LegacySchemaCheck.EnsureAtHead"/> accepts the database.
        /// SQL Server only. The Model column is empty: no EF6 model exists for a database the EF Core model created.
        /// </summary>
        public static void WriteLegacyHead(DbContext context, string contextKey, string migrationId)
        {
            Guard.NotNull(context, nameof(context));
            Guard.NotEmpty(contextKey, nameof(contextKey));
            Guard.NotEmpty(migrationId, nameof(migrationId));

            context.Database.ExecuteSqlRaw(@"
IF OBJECT_ID(N'[dbo].[__MigrationHistory]', N'U') IS NULL
CREATE TABLE [dbo].[__MigrationHistory] (
    [MigrationId] nvarchar(150) NOT NULL,
    [ContextKey] nvarchar(300) NOT NULL,
    [Model] varbinary(max) NOT NULL,
    [ProductVersion] nvarchar(32) NOT NULL,
    CONSTRAINT [PK_dbo.__MigrationHistory] PRIMARY KEY CLUSTERED ([MigrationId] ASC, [ContextKey] ASC)
);");

            context.Database.ExecuteSqlRaw(
                "INSERT INTO [dbo].[__MigrationHistory] ([MigrationId], [ContextKey], [Model], [ProductVersion]) VALUES ({0}, {1}, 0x, {2})",
                migrationId, contextKey, LegacyProductVersion);
        }

        /// <summary>
        /// EF6 named every primary key PK_dbo.{Table} and indexed the key of each table-per-type subtype table as IX_{Column}.
        /// <see cref="ObjectContextBase"/>'s conventions reproduce this, except where EF Core cannot: a TPT hierarchy, such as
        /// CustomerContent's, shares one key name and has no subtype key index. These statements rename and create them,
        /// for the tables <paramref name="include"/> accepts or all.
        /// </summary>
        internal static IEnumerable<string> GetLegacySqlServerNamesSql(IModel model, Func<ITable, bool> include = null)
        {
            foreach (var table in model.GetRelationalModel().Tables.Where(include ?? (_ => true)))
            {
                var schema = table.Schema ?? "dbo";
                var key = table.PrimaryKey;
                if (key == null)
                {
                    continue;
                }

                var legacyKeyName = "PK_dbo." + table.Name;
                if (key.Name != legacyKeyName)
                {
                    yield return $"EXEC sp_rename N'[{schema}].[{key.Name}]', N'{legacyKeyName}', N'OBJECT'";
                }

                var isTptSubtype = table.EntityTypeMappings.Any(m =>
                    m.TypeBase is IEntityType entityType && entityType.BaseType != null && entityType.BaseType.GetTableName() != table.Name);

                if (isTptSubtype)
                {
                    var indexName = "IX_" + string.Join("_", key.Columns.Select(c => c.Name));
                    var columns = string.Join(", ", key.Columns.Select(c => $"[{c.Name}] ASC"));
                    yield return $"CREATE NONCLUSTERED INDEX [{indexName}] ON [{schema}].[{table.Name}] ({columns})";
                }
            }
        }

        private static IEnumerable<string> ReadSqlResource(string fileName)
        {
            return new SqlFileTokenizer(fileName, typeof(InstallDatabaseInitializer).Assembly).Tokenize().ToList();
        }
    }
}
