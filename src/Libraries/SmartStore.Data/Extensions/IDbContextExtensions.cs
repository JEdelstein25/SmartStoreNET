using System;
using System.Linq;
using System.Linq.Expressions;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SmartStore.Core;
using SmartStore.Core.Data;

namespace SmartStore
{
    public static class IDbContextExtensions
    {
        private static readonly Regex _goSeparator = new Regex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Loads the database copy.
        /// </summary>
        public static T LoadDatabaseCopy<T>(this IDbContext context, T currentCopy) where T : BaseEntity
        {
            return InnerGetCopy(context, currentCopy, e => e.GetDatabaseValues());
        }

        /// <summary>
        /// Loads the original copy.
        /// </summary>
        public static T LoadOriginalCopy<T>(this IDbContext context, T currentCopy) where T : BaseEntity
        {
            return InnerGetCopy(context, currentCopy, e => e.OriginalValues);
        }

        public static EntityEntry<T> GetEntry<T>(this IDbContext context, T entity) where T : BaseEntity
        {
            return CastOrThrow(context).Entry(entity);
        }

        public static bool IsPropertyModified<T>(this IDbContext ctx, T entity, Expression<Func<T, object>> propertySelector)
            where T : BaseEntity
        {
            return TryGetModifiedProperty(ctx, entity, propertySelector, out _);
        }

        public static bool TryGetModifiedProperty<T>(this IDbContext ctx, T entity, Expression<Func<T, object>> propertySelector, out object originalValue)
            where T : BaseEntity
        {
            Guard.NotNull(entity, nameof(entity));
            Guard.NotNull(propertySelector, nameof(propertySelector));

            var propertyName = propertySelector.ExtractMemberInfo().Name;
            return ctx.TryGetModifiedProperty(entity, propertyName, out originalValue);
        }

        /// <summary>
        /// Executes the <c>DBCC SHRINKDATABASE(0)</c> command against the SQL Server (Express) database
        /// </summary>
        /// <returns><c>true</c>, when the operation completed successfully.</returns>
        public static bool ShrinkDatabase(this IDbContext context)
        {
            if (DataSettings.Current.IsSqlServer)
            {
                try
                {
                    context.ExecuteSqlCommand("DBCC SHRINKDATABASE(0)", true);
                    return true;
                }
                catch { }
            }

            return false;
        }

        /// <summary>
        /// Executes a SQL script that may contain GO batch separators, one batch at a time.
        /// </summary>
        /// <remarks>
        /// EF6 ran SQL Server scripts through SQL Server Management Objects, which have no .NET 10 equivalent
        /// that this library references; splitting on GO lines covers what the admin SQL console needs.
        /// </remarks>
        public static int ExecuteSqlThroughSmo(this IDbContext ctx, string sql)
        {
            Guard.NotEmpty(sql, "sql");

            var result = 0;

            foreach (var batch in _goSeparator.Split(sql).Where(x => x.HasValue() && x.Trim().Length > 0))
            {
                result += ctx.ExecuteSqlCommand(batch);
            }

            return result;
        }

        #region Utils

        private static T InnerGetCopy<T>(IDbContext context, T currentCopy, Func<EntityEntry<T>, PropertyValues> func) where T : BaseEntity
        {
            var dbContext = CastOrThrow(context);

            // Only tracked entities have original or database values.
            var entry = dbContext.ChangeTracker.Entries<T>().FirstOrDefault(e => e.Entity == currentCopy);

            return entry != null
                ? func(entry)?.ToObject() as T
                : null;
        }

        private static DbContext CastOrThrow(IDbContext context)
        {
            if (context is not DbContext dbContext)
            {
                throw new InvalidOperationException("Context does not support operation.");
            }

            return dbContext;
        }

        #endregion
    }
}
