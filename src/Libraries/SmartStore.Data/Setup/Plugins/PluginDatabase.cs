using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using SmartStore.Core;

namespace SmartStore.Data.Setup.Plugins
{
    /// <summary>
    /// Creates, drops and checks the tables of a <see cref="PluginObjectContext"/> in the shop's database, on SQL Server and PostgreSQL.
    /// Replaces the EF6 migrations plugins ran on install and uninstall. Tables that exist are never altered: an old shop's plugin
    /// tables and their __MigrationHistory rows stay as SmartStoreNET 4.2 left them.
    /// </summary>
    /// <example>
    /// In the plugin:
    /// <code>
    /// public override void Install()
    /// {
    ///     using (var ctx = new TaxRateObjectContext(PluginObjectContext.CreateOptions&lt;TaxRateObjectContext&gt;(dataProvider, connectionString)))
    ///     {
    ///         PluginDatabase.Install(ctx);
    ///     }
    ///     base.Install();
    /// }
    /// </code>
    /// Uninstall calls <see cref="Uninstall"/> the same way, and the plugin's startup calls <see cref="EnsureAtHead"/>.
    /// </example>
    public static class PluginDatabase
    {
        /// <summary>
        /// Creates the tables of the plugin's model that are missing, with their indexes and foreign keys, and returns whether it created any.
        /// When it creates tables on a SQL Server database with __MigrationHistory and the plugin has no rows there, it records the plugin's
        /// head migration, as an install by 4.2 would have. When every table exists it changes nothing.
        /// The core schema must exist: on PostgreSQL that includes the case-insensitive collation the plugin's text columns use.
        /// </summary>
        /// <exception cref="LegacySchemaException">The plugin's __MigrationHistory rows are not at its head. Nothing was written.</exception>
        public static bool Install(PluginObjectContext context)
        {
            Guard.NotNull(context, nameof(context));

            EnsureOwnEntitiesOnly(context);
            EnsureAtHead(context);

            var defaultSchema = GetDefaultSchema(context);
            var existing = GetExistingTables(context);
            var missing = GetTables(context, defaultSchema).Where(x => !existing.Contains(x)).ToHashSet();
            if (missing.Count == 0)
            {
                return false;
            }

            var model = context.GetService<IDesignTimeModel>().Model;

            // The operations RelationalDatabaseCreator.CreateTables runs, limited to the missing tables. That leaves out what the
            // core install already created, such as the collation on PostgreSQL (an AlterDatabaseOperation).
            var operations = context.GetService<IMigrationsModelDiffer>()
                .GetDifferences(null, model.GetRelationalModel())
                .Where(x => x switch
                {
                    CreateTableOperation op => missing.Contains((op.Schema ?? defaultSchema, op.Name)),
                    CreateIndexOperation op => missing.Contains((op.Schema ?? defaultSchema, op.Table)),
                    AddForeignKeyOperation op => missing.Contains((op.Schema ?? defaultSchema, op.Table)),
                    _ => false
                })
                .ToList();

            // PostgreSQL databases never had EF6 migrations, so they get no history (decision #129).
            var isSqlServer = context.Database.IsSqlServer();
            var writeHead = isSqlServer
                && existing.Contains((defaultSchema, "__MigrationHistory"))
                && LegacySchemaCheck.ReadHead(context.Database.GetDbConnection(), context.ContextKey) == null;

            using var transaction = context.Database.BeginTransaction();

            Execute(context, operations, model);

            if (isSqlServer)
            {
                foreach (var sql in InstallDatabaseInitializer.GetLegacySqlServerNamesSql(model, x => missing.Contains((x.Schema ?? defaultSchema, x.Name))))
                {
                    context.Database.ExecuteSqlRaw(sql);
                }
            }

            if (writeHead)
            {
                InstallDatabaseInitializer.WriteLegacyHead(context, context.ContextKey, context.HeadMigrationId);
            }

            transaction.Commit();
            return true;
        }

        /// <summary>
        /// Drops the plugin's tables, their foreign keys first, and on SQL Server deletes the plugin's __MigrationHistory rows.
        /// Tables and rows of the core and of other plugins stay. Tables that do not exist are skipped.
        /// </summary>
        public static void Uninstall(PluginObjectContext context)
        {
            Guard.NotNull(context, nameof(context));

            EnsureOwnEntitiesOnly(context);

            var defaultSchema = GetDefaultSchema(context);
            var existing = GetExistingTables(context);
            var tables = GetTables(context, defaultSchema).Where(existing.Contains).ToHashSet();

            var foreignKeys = Query(context,
                "SELECT TABLE_SCHEMA, TABLE_NAME, CONSTRAINT_NAME FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS WHERE CONSTRAINT_TYPE = 'FOREIGN KEY'",
                r => (Schema: r.GetString(0), Table: r.GetString(1), Name: r.GetString(2)));

            var operations = new List<MigrationOperation>();
            operations.AddRange(foreignKeys
                .Where(fk => tables.Contains((fk.Schema, fk.Table)))
                .Select(fk => new DropForeignKeyOperation { Schema = fk.Schema, Table = fk.Table, Name = fk.Name }));
            operations.AddRange(tables.Select(x => new DropTableOperation { Schema = x.Schema, Name = x.Name }));

            using var transaction = context.Database.BeginTransaction();

            Execute(context, operations, context.GetService<IDesignTimeModel>().Model);

            if (context.Database.IsSqlServer() && existing.Contains((defaultSchema, "__MigrationHistory")))
            {
                context.Database.ExecuteSqlRaw("DELETE FROM [dbo].[__MigrationHistory] WHERE [ContextKey] = {0}", context.ContextKey);
            }

            transaction.Commit();
        }

        /// <summary>
        /// The startup check of a plugin, without changing anything: on SQL Server, when __MigrationHistory has rows for the plugin's
        /// <see cref="PluginObjectContext.ContextKey"/>, the latest must be its <see cref="PluginObjectContext.HeadMigrationId"/>.
        /// A plugin without rows passes: it is not installed, or this version installed it on a database without EF6 history.
        /// PostgreSQL databases never had EF6 history and always pass.
        /// </summary>
        /// <exception cref="LegacySchemaException">The plugin's schema is older (or newer) than its 4.2 head.</exception>
        public static void EnsureAtHead(PluginObjectContext context)
        {
            Guard.NotNull(context, nameof(context));

            if (!context.Database.IsSqlServer())
            {
                return;
            }

            var connection = context.Database.GetDbConnection();
            if (LegacySchemaCheck.ReadHead(connection, context.ContextKey) != null)
            {
                LegacySchemaCheck.EnsureAtHead(connection, context.ContextKey, context.HeadMigrationId);
            }
        }

        /// <summary>
        /// The tables of the plugin's model as (schema, name), with <paramref name="defaultSchema"/> for tables without one.
        /// </summary>
        private static List<(string Schema, string Name)> GetTables(PluginObjectContext context, string defaultSchema)
        {
            return context.Model.GetRelationalModel().Tables
                .Select(x => (x.Schema ?? defaultSchema, x.Name))
                .ToList();
        }

        /// <summary>
        /// Refuses models that map a core entity, because their tables are not the plugin's to create or drop.
        /// </summary>
        private static void EnsureOwnEntitiesOnly(PluginObjectContext context)
        {
            var coreEntity = context.Model.GetEntityTypes().FirstOrDefault(x => x.ClrType.Assembly == typeof(BaseEntity).Assembly);
            if (coreEntity != null)
            {
                throw new InvalidOperationException(
                    $"The model of {context.GetType().Name} maps the core entity {coreEntity.ClrType.Name}. A plugin context maps only " +
                    "the plugin's own entities; reference core entities by their id, without a navigation property.");
            }
        }

        private static HashSet<(string Schema, string Name)> GetExistingTables(DbContext context)
        {
            // INFORMATION_SCHEMA works on SQL Server and PostgreSQL alike.
            return Query(context, "SELECT TABLE_SCHEMA, TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'",
                r => (r.GetString(0), r.GetString(1))).ToHashSet();
        }

        private static string GetDefaultSchema(DbContext context)
        {
            return context.Model.GetDefaultSchema()
                ?? Query(context, context.Database.IsSqlServer() ? "SELECT SCHEMA_NAME()" : "SELECT current_schema()", r => r.GetString(0)).Single();
        }

        private static void Execute(DbContext context, IReadOnlyList<MigrationOperation> operations, IModel model)
        {
            var commands = context.GetService<IMigrationsSqlGenerator>().Generate(operations, model);
            context.GetService<IMigrationCommandExecutor>().ExecuteNonQuery(commands, context.GetService<IRelationalConnection>());
        }

        private static List<T> Query<T>(DbContext context, string sql, Func<DbDataReader, T> read)
        {
            var connection = context.Database.GetDbConnection();
            var wasClosed = connection.State == ConnectionState.Closed;
            if (wasClosed)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;

                using var reader = command.ExecuteReader();
                var result = new List<T>();
                while (reader.Read())
                {
                    result.Add(read(reader));
                }

                return result;
            }
            finally
            {
                if (wasClosed)
                {
                    connection.Close();
                }
            }
        }
    }
}
