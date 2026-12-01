using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Proxies.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using SmartStore.ComponentModel;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using SmartStore.Utilities;
using EfState = Microsoft.EntityFrameworkCore.EntityState;
using EntityState = SmartStore.Core.Data.EntityState;

namespace SmartStore.Data
{
    public abstract partial class ObjectContextBase : IDbContext
    {
        private static readonly MethodInfo _sqlQueryEntityMethod = typeof(ObjectContextBase)
            .GetMethod(nameof(SqlQueryEntity), BindingFlags.NonPublic | BindingFlags.Instance);

        private bool _isDetectingChanges;

        /// <summary>
        /// The command timeout from the app setting <c>sm:EfCommandTimeout</c>, applied by the data providers.
        /// </summary>
        public static int? CommandTimeoutInSeconds { get; } = CommonHelper.GetAppSetting<int?>("sm:EfCommandTimeout");

        public bool HooksEnabled { get; set; } = true;

        #region IDbContext members

        public virtual string CreateDatabaseScript()
        {
            return Database.GenerateCreateScript();
        }

        public new DbSet<TEntity> Set<TEntity>() where TEntity : BaseEntity
        {
            return base.Set<TEntity>();
        }

        /// <summary>
        /// Executes a stored procedure that returns entities. <paramref name="commandText"/> is the procedure name;
        /// the parameters must be <see cref="DbParameter"/> instances. SQL Server only.
        /// </summary>
        public virtual IList<TEntity> ExecuteStoredProcedureList<TEntity>(string commandText, params object[] parameters) where TEntity : BaseEntity, new()
        {
            if (!Database.IsSqlServer())
            {
                throw new NotSupportedException("Stored procedures are only supported on SQL Server.");
            }

            var sql = "EXEC " + commandText;
            var firstParam = true;

            foreach (var p in (parameters ?? Array.Empty<object>()).Cast<DbParameter>())
            {
                sql += firstParam ? " " : ", ";
                firstParam = false;

                sql += "@" + p.ParameterName;
                if (p.Direction == ParameterDirection.InputOutput || p.Direction == ParameterDirection.Output)
                {
                    sql += " output";
                }
            }

            // A tracking query attaches the results, and like EF6's Attach returns an instance that is already tracked.
            var query = Set<TEntity>().FromSqlRaw(sql, parameters ?? Array.Empty<object>());
            return ForceNoTracking
                ? query.AsNoTracking().ToList()
                : query.ToList();
        }

        /// <summary>
        /// Creates a raw SQL query that will return elements of the given generic type.  
        /// The type can be any type that has properties that match the names of the columns returned from the query, 
        /// or can be a simple primitive type. The type does not have to be an entity type. 
        /// The results of this query are never tracked by the context even if the type of object returned is an entity type.
        /// </summary>
        /// <typeparam name="TElement">The type of object returned by the query.</typeparam>
        /// <param name="sql">The SQL query string.</param>
        /// <param name="parameters">The parameters to apply to the SQL query string.</param>
        /// <returns>Result</returns>
        public IEnumerable<TElement> SqlQuery<TElement>(string sql, params object[] parameters)
        {
            parameters ??= Array.Empty<object>();

            // EF Core's SqlQuery rejects types with navigations, so entity types go through FromSql.
            if (typeof(BaseEntity).IsAssignableFrom(typeof(TElement)) && Model.FindEntityType(typeof(TElement)) != null)
            {
                return (IEnumerable<TElement>)_sqlQueryEntityMethod.MakeGenericMethod(typeof(TElement)).Invoke(this, new object[] { sql, parameters });
            }

            // AsEnumerable: callers' LINQ operators (e.g. FirstOrDefault) must not be composed into the SQL.
            return Database.SqlQueryRaw<TElement>(sql, parameters).AsEnumerable();
        }

        private IEnumerable<TEntity> SqlQueryEntity<TEntity>(string sql, object[] parameters) where TEntity : BaseEntity
        {
            return Set<TEntity>().FromSqlRaw(sql, parameters).AsNoTracking().AsEnumerable();
        }

        public int ExecuteSqlCommand(string sql, bool doNotEnsureTransaction = false, int? timeout = null, params object[] parameters)
        {
            Guard.NotEmpty(sql, "sql");

            parameters ??= Array.Empty<object>();

            int? previousTimeout = null;
            if (timeout.HasValue)
            {
                previousTimeout = Database.GetCommandTimeout();
                Database.SetCommandTimeout(timeout);
            }

            try
            {
                // EF6's TransactionalBehavior.EnsureTransaction: run in a transaction unless one is active already.
                if (doNotEnsureTransaction || Database.CurrentTransaction != null)
                {
                    return Database.ExecuteSqlRaw(sql, parameters);
                }

                using (var tx = Database.BeginTransaction())
                {
                    var result = Database.ExecuteSqlRaw(sql, parameters);
                    tx.Commit();
                    return result;
                }
            }
            finally
            {
                if (timeout.HasValue)
                {
                    Database.SetCommandTimeout(previousTimeout);
                }
            }
        }

        public int? ExecuteSqlCommandSafe(string sql, bool doNotEnsureTransaction = false, int? timeout = null, params object[] parameters)
        {
            try
            {
                return ExecuteSqlCommand(sql, doNotEnsureTransaction, timeout, parameters);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Checks whether the underlying ORM mapper is currently in the process of detecting changes.
        /// </summary>
        public virtual bool IsDetectingChanges()
        {
            return _isDetectingChanges;
        }

        public void DetectChanges()
        {
            base.ChangeTracker.DetectChanges();
        }

        public bool HasChanges => GetChangedEntries().Any();

        public virtual bool IsModified(BaseEntity entity)
        {
            Guard.NotNull(entity, nameof(entity));

            var entry = this.Entry((object)entity);
            return entry.HasChanges(this);
        }

        public bool TryGetModifiedProperty(BaseEntity entity, string propertyName, out object originalValue)
        {
            Guard.NotNull(entity, nameof(entity));

            if (entity.IsTransientRecord())
            {
                originalValue = null;
                return false;
            }

            var entry = this.Entry((object)entity);
            return entry.TryGetModifiedProperty(this, propertyName, out originalValue);
        }

        public IDictionary<string, object> GetModifiedProperties(BaseEntity entity)
        {
            return this.Entry((object)entity).GetModifiedProperties(this);
        }

        // required for UoW implementation
        public string Alias { get; internal set; }

        // performance on bulk inserts
        public bool AutoDetectChangesEnabled
        {
            get => this.ChangeTracker.AutoDetectChangesEnabled;
            set => this.ChangeTracker.AutoDetectChangesEnabled = value;
        }

        /// <summary>
        /// EF Core does not validate entities on save; the flag is kept for API compatibility only.
        /// </summary>
        public bool ValidateOnSaveEnabled { get; set; } = true;

        /// <summary>
        /// Whether <see cref="EfRepository{T}.Create"/> creates lazy-loading proxies.
        /// Queries always return proxies when the options use lazy-loading proxies; EF Core cannot switch that per context.
        /// </summary>
        public bool ProxyCreationEnabled { get; set; } = true;

        public bool LazyLoadingEnabled
        {
            get => this.ChangeTracker.LazyLoadingEnabled;
            set => this.ChangeTracker.LazyLoadingEnabled = value;
        }

        public bool ForceNoTracking { get; set; }

        public bool AutoCommitEnabled { get; set; } = true;

        /// <summary>
        /// Whether the options use lazy-loading proxies (UseLazyLoadingProxies).
        /// </summary>
        internal bool ProxiesConfigured
            => this.GetService<IDbContextOptions>().FindExtension<ProxiesOptionsExtension>()?.UseLazyLoadingProxies == true;

        public ITransaction BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Unspecified)
        {
            var tx = isolationLevel == IsolationLevel.Unspecified
                ? Database.BeginTransaction()
                : Database.BeginTransaction(isolationLevel);

            return new DbContextTransactionWrapper(tx);
        }

        public void UseTransaction(DbTransaction transaction)
        {
            this.Database.UseTransaction(transaction);
        }

        private IEnumerable<IMergedData> GetMergeableEntitiesFromChangeTracker()
        {
            return base.ChangeTracker.Entries()
                .Where(x => x.State != EfState.Detached)
                .Select(x => x.Entity)
                .OfType<IMergedData>();
        }

        #endregion

        #region Utils

        /// <summary>
        /// Resolves the connection string from the <c>Settings.txt</c> file
        /// </summary>
        /// <returns>The connection string</returns>
        public static string GetConnectionString()
        {
            if (DataSettings.Current.IsValid())
            {
                return DataSettings.Current.DataConnectionString;
            }

            throw Error.Application("A connection string could not be resolved. Either the database is not installed, or the file 'Settings.txt' does not exist or contains invalid content.");
        }

        public new TEntity Attach<TEntity>(TEntity entity) where TEntity : BaseEntity
        {
            var dbSet = Set<TEntity>();
            var alreadyAttached = dbSet.Local.FirstOrDefault(x => x.Id == entity.Id);

            if (alreadyAttached == null)
            {
                dbSet.Attach(entity);
                return entity;
            }

            return alreadyAttached;
        }

        public bool IsAttached<TEntity>(TEntity entity) where TEntity : BaseEntity
        {
            if (entity != null)
            {
                return Set<TEntity>().Local.Any(x => x.Id == entity.Id);
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int DetachEntity<TEntity>(TEntity entity, bool deep = false) where TEntity : BaseEntity
        {
            return DetachInternal(entity, deep ? new HashSet<BaseEntity>() : null, deep);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int DetachEntities<TEntity>(bool unchangedEntitiesOnly = true, bool deep = false) where TEntity : BaseEntity
        {
            return DetachEntities(o => o is TEntity, unchangedEntitiesOnly, deep);
        }

        public int DetachEntities(Func<BaseEntity, bool> predicate, bool unchangedEntitiesOnly = true, bool deep = false)
        {
            Guard.NotNull(predicate, nameof(predicate));

            var numDetached = 0;

            using (new DbContextScope(this, autoDetectChanges: false, lazyLoading: false))
            {
                var entries = this.ChangeTracker.Entries<BaseEntity>().Where(Match).ToList();

                HashSet<BaseEntity> objSet = deep ? new HashSet<BaseEntity>() : null;

                foreach (var entry in entries)
                {
                    numDetached += DetachInternal(entry, objSet, deep);
                }

                return numDetached;
            }

            bool Match(EntityEntry<BaseEntity> entry)
            {
                if (entry.State != EfState.Detached && predicate(entry.Entity))
                {
                    return unchangedEntitiesOnly
                        ? entry.State == EfState.Unchanged
                        : true;
                }

                return false;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int DetachInternal(BaseEntity obj, ISet<BaseEntity> objSet, bool deep)
        {
            if (obj == null)
                return 0;

            return DetachInternal(this.Entry(obj), objSet, deep);
        }

        internal int DetachInternal(EntityEntry<BaseEntity> entry, ISet<BaseEntity> objSet, bool deep)
        {
            var obj = entry.Entity;
            int numDetached = 0;

            if (deep)
            {
                // This is to prevent an infinite recursion when the child object has a navigation property
                // that points back to the parent
                if (objSet != null && !objSet.Add(obj))
                    return 0;

                // Recursively detach all navigation properties
                foreach (var prop in FastProperty.GetProperties(obj.GetUnproxiedType()).Values)
                {
                    if (typeof(BaseEntity).IsAssignableFrom(prop.Property.PropertyType))
                    {
                        numDetached += DetachInternal(prop.GetValue(obj) as BaseEntity, objSet, deep);
                    }
                    else if (typeof(IEnumerable<BaseEntity>).IsAssignableFrom(prop.Property.PropertyType))
                    {
                        var val = prop.GetValue(obj);
                        if (val is IEnumerable<BaseEntity> list)
                        {
                            foreach (var item in list.ToList())
                            {
                                numDetached += DetachInternal(item, objSet, deep);
                            }
                        }
                    }
                }
            }

            entry.State = EfState.Detached;
            numDetached++;

            return numDetached;
        }

        public void ChangeState<TEntity>(TEntity entity, EntityState requestedState) where TEntity : BaseEntity
        {
            var entry = this.Entry(entity);
            var efState = requestedState.ToEfState();

            if (entry.State != efState)
            {
                // Only change state when requested state differs,
                // because EF internally sets all properties to modified
                // if necessary, even when requested state equals current state.
                entry.State = efState;
            }
        }

        public void ReloadEntity<TEntity>(TEntity entity) where TEntity : BaseEntity
        {
            this.Entry((object)entity).ReloadEntity();
        }

        #endregion

        #region Nested classes

        private class DbContextTransactionWrapper : ITransaction
        {
            private readonly IDbContextTransaction _tx;

            public DbContextTransactionWrapper(IDbContextTransaction tx)
            {
                Guard.NotNull(tx, nameof(tx));

                _tx = tx;
            }

            public void Commit()
            {
                _tx.Commit();
            }

            public void Rollback()
            {
                if (_tx.GetDbTransaction().Connection != null)
                    _tx.Rollback();
            }

            public void Dispose()
            {
                _tx.Dispose();
            }
        }

        #endregion
    }
}
