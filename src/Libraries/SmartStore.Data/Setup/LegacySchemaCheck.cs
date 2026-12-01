using System;
using System.Data;
using System.Data.Common;

namespace SmartStore.Data.Setup
{
    /// <summary>
    /// Checks, without changing anything, that an existing database is at the schema this version expects.
    /// SmartStoreNET 4.2 and older recorded their EF6 migrations in __MigrationHistory, one ContextKey per context.
    /// This version runs no migrations: a shop whose head migration is older must be upgraded with the old 4.2 release first.
    /// </summary>
    public static class LegacySchemaCheck
    {
        public const string CoreContextKey = "SmartStore.Core";

        /// <summary>
        /// The last EF6 migration of SmartStoreNET 4.2.
        /// </summary>
        public const string CoreHeadMigrationId = "202112171231491_V420Resources";

        /// <summary>
        /// Throws <see cref="LegacySchemaException"/> unless the latest __MigrationHistory row of <paramref name="contextKey"/>
        /// is <paramref name="expectedHead"/>. Runs only SELECT statements; opens and closes <paramref name="connection"/>
        /// if it is closed.
        /// </summary>
        public static void EnsureAtHead(DbConnection connection, string contextKey, string expectedHead)
        {
            if (!HistoryTableExists(connection))
            {
                throw new LegacySchemaException(contextKey, expectedHead, null,
                    $"The database has no __MigrationHistory table, so it is not a SmartStoreNET 4.2 database. " +
                    $"This version opens only databases at the 4.2 schema ('{expectedHead}' for '{contextKey}'). " +
                    UpgradeAdvice);
            }

            var head = ReadHead(connection, contextKey);
            var comparison = head == null ? -1 : string.CompareOrdinal(head, expectedHead);

            if (comparison < 0)
            {
                var found = head == null
                    ? $"has no __MigrationHistory rows for '{contextKey}'"
                    : $"is at migration '{head}' for '{contextKey}'";

                throw new LegacySchemaException(contextKey, expectedHead, head,
                    $"The database {found}, which is older than the SmartStoreNET 4.2 schema ('{expectedHead}') this version requires. " +
                    UpgradeAdvice);
            }

            if (comparison > 0)
            {
                throw new LegacySchemaException(contextKey, expectedHead, head,
                    $"The database is at migration '{head}' for '{contextKey}', which is newer than the SmartStoreNET 4.2 schema ('{expectedHead}') " +
                    "this version knows. It was changed by another version of SmartStoreNET; open it with that version.");
            }
        }

        /// <summary>
        /// The latest MigrationId recorded for <paramref name="contextKey"/>, or null when there is no __MigrationHistory table
        /// or no row for that key. EF6 migration ids start with their timestamp, so the highest id is the head.
        /// </summary>
        public static string ReadHead(DbConnection connection, string contextKey)
        {
            if (!HistoryTableExists(connection))
            {
                return null;
            }

            return ExecuteScalar(connection,
                "SELECT MAX(\"MigrationId\") FROM \"__MigrationHistory\" WHERE \"ContextKey\" = @contextKey",
                contextKey) as string;
        }

        private const string UpgradeAdvice =
            "Upgrade the shop with the old SmartStoreNET 4.2 release first: start 4.2 once against this database so that it applies its migrations, " +
            "then start this version again. This version never changes the schema of an existing database.";

        private static bool HistoryTableExists(DbConnection connection)
        {
            // INFORMATION_SCHEMA works on SQL Server and PostgreSQL alike.
            return ExecuteScalar(connection,
                "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = '__MigrationHistory'",
                null) is var count && Convert.ToInt64(count) > 0;
        }

        private static object ExecuteScalar(DbConnection connection, string sql, string contextKey)
        {
            var wasClosed = connection.State == ConnectionState.Closed;
            if (wasClosed)
            {
                connection.Open();
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;

                if (contextKey != null)
                {
                    var parameter = command.CreateParameter();
                    parameter.ParameterName = "@contextKey";
                    parameter.Value = contextKey;
                    command.Parameters.Add(parameter);
                }

                var result = command.ExecuteScalar();
                return result == DBNull.Value ? null : result;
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

    /// <summary>
    /// The database is not at the schema this version expects; see <see cref="LegacySchemaCheck"/>.
    /// </summary>
    public sealed class LegacySchemaException : Exception
    {
        public LegacySchemaException(string contextKey, string expectedHead, string actualHead, string message)
            : base(message)
        {
            ContextKey = contextKey;
            ExpectedHead = expectedHead;
            ActualHead = actualHead;
        }

        public string ContextKey { get; }

        public string ExpectedHead { get; }

        /// <summary>
        /// The latest MigrationId found for <see cref="ContextKey"/>, or null when there is none.
        /// </summary>
        public string ActualHead { get; }
    }
}
