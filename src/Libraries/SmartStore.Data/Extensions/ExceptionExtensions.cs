using System;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace SmartStore
{
    public static class ExceptionExtensions
    {
        /// <summary>
        /// Checks whether the inner exception indicates uniqueness violation.
        /// SQL Server: 2627 = Unique constraint error, 547 = Constraint check violation, 2601 = Duplicated key row error.
        /// PostgreSQL: 23505 = unique_violation, 23503 = foreign_key_violation.
        /// </summary>
        public static bool IsUniquenessViolationException(this DbUpdateException exception)
        {
            if (FindInner<SqlException>(exception) is SqlException sqlException)
            {
                switch (sqlException.Number)
                {
                    case 2627:  // Unique constraint error
                    case 547:   // Constraint check violation
                    case 2601:  // Duplicated key row error
                        return true;
                    default:
                        return false;
                }
            }

            if (FindInner<PostgresException>(exception) is PostgresException pgException)
            {
                return pgException.SqlState == PostgresErrorCodes.UniqueViolation
                    || pgException.SqlState == PostgresErrorCodes.ForeignKeyViolation;
            }

            return false;
        }

        /// <summary>
        /// Checks whether the exception or its inner exceptions indicate a deadlock error
        /// (SQL Server 1205, PostgreSQL 40P01).
        /// </summary>
        public static bool IsDeadlockException(this Exception exception)
        {
            if (FindInner<SqlException>(exception) is SqlException sqlException)
            {
                return sqlException.Number == 1205;
            }

            if (FindInner<PostgresException>(exception) is PostgresException pgException)
            {
                return pgException.SqlState == PostgresErrorCodes.DeadlockDetected;
            }

            return false;
        }

        /// <summary>
        /// Checks whether the exception indicates attaching an already attached entity (HResult -2146233079)
        /// "The instance of entity type 'x' cannot be tracked because another instance with the same key value is already being tracked."
        /// </summary>
        public static bool IsAlreadyAttachedEntityException(this InvalidOperationException exception)
        {
            return exception != null && exception.HResult == -2146233079;
        }

        private static T FindInner<T>(Exception exception) where T : Exception
        {
            // EF6 wrapped the provider exception up to two levels deep.
            for (var ex = exception; ex != null; ex = ex.InnerException)
            {
                if (ex is T match)
                    return match;
            }

            return null;
        }
    }
}
