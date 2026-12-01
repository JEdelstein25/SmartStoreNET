using System.Data;
using System.Diagnostics;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core;
using SmartStore.Core.Data;

namespace SmartStore
{
    public static class DbContextExtensions
    {
        public static bool ColumnExists(this DbContext context, string tableName, string columnName)
        {
            if (context != null && tableName.HasValue() && columnName.HasValue())
            {
                var col = context.Database
                    .SqlQuery<string>($"Select column_name From INFORMATION_SCHEMA.COLUMNS Where table_name = {tableName} And column_name = {columnName}")
                    .AsEnumerable()
                    .FirstOrDefault();

                return col.HasValue();
            }

            return false;
        }

        public static void ColumnEnsure(this DbContext context, string tableName, string columnName, string columnDataType)
        {
            if (!context.ColumnExists(tableName, columnName))
            {
                context.Database.ExecuteSqlRaw("ALTER TABLE {0} ADD {1} {2}".FormatWith(tableName, columnName, columnDataType));
            }
        }

        public static void ColumnDelete(this DbContext context, string tableName, string columnName)
        {
            if (context.ColumnExists(tableName, columnName))
            {
                context.Database.ExecuteSqlRaw("ALTER TABLE {0} DROP COLUMN {1}".FormatWith(tableName, columnName));
            }
        }

        public static bool TableExists(this DbContext context, string tableName)
        {
            if (context != null && tableName.HasValue())
            {
                var table = context.Database
                    .SqlQuery<string>($"Select table_name From INFORMATION_SCHEMA.TABLES Where table_name = {tableName}")
                    .AsEnumerable()
                    .FirstOrDefault();

                return table.HasValue();
            }

            return false;
        }

        public static bool DatabaseExists(this DbContext context, string databaseName)
        {
            if (context != null && databaseName.HasValue())
            {
                var query = context.Database.IsNpgsql()
                    ? context.Database.SqlQuery<int>($"Select 1 From pg_database Where datname = {databaseName}")
                    : context.Database.SqlQuery<int>($"Select database_id From sys.databases Where Name = {databaseName}");

                return query.AsEnumerable().FirstOrDefault() > 0;
            }

            return false;
        }

        /// <summary>
        /// Executes an INSERT statement and returns the new identity. SQL Server only (uses <c>@@IDENTITY</c>).
        /// </summary>
        public static int InsertInto(this DbContext context, string sql, params object[] parameters)
        {
            return (int)context.Database.SqlQueryRaw<decimal>(sql + "; SELECT @@IDENTITY;", parameters).AsEnumerable().FirstOrDefault();
        }

        public static int Execute(this DbContext context, string sql, params object[] parameters)
        {
            return context.Database.ExecuteSqlRaw(sql, parameters);
        }

        [Conditional("DEBUG")]
        [DebuggerStepThrough]
        public static void DumpAttachedEntities(this DbContext context)
        {
            context.ChangeTracker.Entries()
                .Where(x => x.State != Microsoft.EntityFrameworkCore.EntityState.Detached)
                .ToList()
                .ForEach(x => "{0} {1} {2}".FormatInvariant((x.Entity as BaseEntity).Id, x.State.ToString(), x.Entity.GetType().Name).Dump());
        }

        [Conditional("DEBUG")]
        [DebuggerStepThrough]
        public static void CreateSqlTimeout(this DbContext context)
        {
            var timeoutErrorSql =
                "CREATE PROCEDURE [dbo].[GetTimeoutError]\r\n" +
                "AS\r\n" +
                "BEGIN\r\n" +
                "  WAITFOR DELAY '00:01:00'\r\n" +
                "  SELECT GETDATE()\r\n" +
                "END";

            var storedProcedureSql =
                "IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[GetTimeoutError]') AND OBJECTPROPERTY(object_id,N'IsProcedure') = 1)" +
                "BEGIN EXEC('" + timeoutErrorSql.Replace("'", "''") + "') END;";

            context.Execute(storedProcedureSql);

            var connectionString = DataSettings.Current.DataConnectionString;
            using (var cmd = new SqlCommand("GetTimeoutError", new SqlConnection(connectionString)))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = 30;    // Seconds.

                cmd.Connection.Open();
                cmd.ExecuteNonQuery();
            }
        }
    }
}
