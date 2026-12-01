using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SmartStore.Core;
using SmartStore.Core.Data.Hooks;
using SmartStore.Utilities;
using EfState = Microsoft.EntityFrameworkCore.EntityState;
using EntityState = SmartStore.Core.Data.EntityState;

namespace SmartStore.Data
{
    public abstract partial class ObjectContextBase
    {
        private SaveChangesOperation _currentSaveOperation;

        private readonly static ConcurrentDictionary<Type, bool> _hookableEntities = new ConcurrentDictionary<Type, bool>();

        private enum SaveStage
        {
            PreSave,
            PostSave
        }

        private IEnumerable<EntityEntry> GetChangedEntries()
        {
            return ChangeTracker.Entries().Where(x => x.State == EfState.Added || x.State == EfState.Modified || x.State == EfState.Deleted);
        }

        public IDbHookHandler DbHookHandler { get; set; } = NullDbHookHandler.Instance;

        public override int SaveChanges()
        {
            var op = _currentSaveOperation;

            if (op != null)
            {
                if (op.Stage == SaveStage.PreSave)
                {
                    // This was called from within a PRE action hook. We must get out:...
                    // 1.) to prevent cyclic calls
                    // 2.) we want new entities in the state tracker (added by pre hooks) to be committed atomically in the core SaveChanges() call later on.
                    return 0;
                }
                else if (op.Stage == SaveStage.PostSave)
                {
                    // This was called from within a POST action hook. Core SaveChanges() has already been called,
                    // but new entities could have been added to the state tracker by hooks.
                    // Therefore we need to commit them and get outta here, otherwise: cyclic nightmare!
                    // DetectChanges() here is important, 'cause we turned it off for the save process.
                    base.ChangeTracker.DetectChanges();
                    return SaveChangesCore();
                }
            }

            _currentSaveOperation = new SaveChangesOperation(this, this.DbHookHandler);

            try
            {
                return _currentSaveOperation.Execute();
            }
            finally
            {
                _currentSaveOperation?.Dispose();
                _currentSaveOperation = null;
            }
        }

        /// <summary>
        /// Implements <see cref="Core.Data.IDbContext.SaveChangesAsync"/>.
        /// </summary>
        public Task<int> SaveChangesAsync()
        {
            return SaveChangesAsync(CancellationToken.None);
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var op = _currentSaveOperation;

            if (op != null)
            {
                if (op.Stage == SaveStage.PreSave)
                {
                    // Called from within a PRE action hook, see SaveChanges().
                    return 0;
                }
                else if (op.Stage == SaveStage.PostSave)
                {
                    // Called from within a POST action hook, see SaveChanges().
                    base.ChangeTracker.DetectChanges();
                    return await SaveChangesCoreAsync(cancellationToken);
                }
            }

            _currentSaveOperation = new SaveChangesOperation(this, this.DbHookHandler);

            try
            {
                return await _currentSaveOperation.ExecuteAsync(cancellationToken);
            }
            finally
            {
                _currentSaveOperation?.Dispose();
                _currentSaveOperation = null;
            }
        }

        /// <summary>
        /// Just calls <c>DbContext.SaveChanges()</c> without any sugar
        /// </summary>
        /// <returns>The number of affected records</returns>
        protected internal int SaveChangesCore()
        {
            return base.SaveChanges(true);
        }

        /// <summary>
        /// Just calls <c>DbContext.SaveChangesAsync()</c> without any sugar
        /// </summary>
        /// <returns>The number of affected records</returns>
        protected internal Task<int> SaveChangesCoreAsync(CancellationToken cancellationToken)
        {
            return base.SaveChangesAsync(true, cancellationToken);
        }

        private void IgnoreMergedData(IEnumerable<IMergedData> entries, bool ignore)
        {
            foreach (var entry in entries)
            {
                entry.MergedDataIgnore = ignore;
            }
        }

        internal bool IsInSaveOperation => _currentSaveOperation != null;

        private static bool IsHookableEntityType(Type entityType)
        {
            var isHookable = _hookableEntities.GetOrAdd(entityType, t =>
            {
                var attr = t.GetAttribute<HookableAttribute>(true);
                if (attr != null)
                {
                    return attr.IsHookable;
                }

                // Entities are hookable by default
                return true;
            });

            return isHookable;
        }

        class SaveChangesOperation : IDisposable
        {
            private SaveStage _stage;
            private IEnumerable<EntityEntry> _changedEntries;
            private ObjectContextBase _ctx;
            private IDbHookHandler _hookHandler;

            public SaveChangesOperation(ObjectContextBase ctx, IDbHookHandler hookHandler)
            {
                _ctx = ctx;
                _hookHandler = hookHandler ?? NullDbHookHandler.Instance;
            }

            public IEnumerable<EntityEntry> ChangedEntries => _changedEntries;

            public SaveStage Stage => _stage;

            private IDisposable ExecuteCore()
            {
                var autoDetectChanges = _ctx.ChangeTracker.AutoDetectChangesEnabled;
                IEnumerable<IMergedData> mergeableEntities = null;

                // Suppress implicit DetectChanges() calls by EF,
                // e.g. called by SaveChanges(), ChangeTracker.Entries() etc.
                _ctx.ChangeTracker.AutoDetectChangesEnabled = false;

                // Get all attached entries implementing IMergedData,
                // we need to ignore merge on them. Otherwise
                // EF's change detection may think that properties has changed
                // where they actually didn't.
                mergeableEntities = _ctx.GetMergeableEntitiesFromChangeTracker().ToArray();

                // Now ignore merged data, otherwise merged data will be saved to database
                _ctx.IgnoreMergedData(mergeableEntities, true);

                // We must detect changes earlier in the process
                // before hooks are executed. Therefore we suppressed the
                // implicit DetectChanges() call by EF and call it here explicitly.
                _ctx.ChangeTracker.DetectChanges();

                // Now get changed entries. Materialized, because states change during saving.
                _changedEntries = _ctx.GetChangedEntries().ToArray();

                // pre
                PreExecute(out IEnumerable<IHookedEntity> changedHookEntries);

                return new ActionDisposable(endExecute);

                void endExecute()
                {
                    try
                    {
                        // post
                        PostExecute(changedHookEntries);
                    }
                    finally
                    {
                        _ctx.ChangeTracker.AutoDetectChangesEnabled = autoDetectChanges;
                        _ctx.IgnoreMergedData(mergeableEntities, false);
                    }
                }
            }

            public int Execute()
            {
                using (ExecuteCore())
                {
                    return _ctx.SaveChangesCore();
                }
            }

            public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
            {
                using (ExecuteCore())
                {
                    return await _ctx.SaveChangesCoreAsync(cancellationToken);
                }
            }

            private IEnumerable<IDbSaveHook> PreExecute(out IEnumerable<IHookedEntity> changedHookEntries)
            {
                bool enableHooks = false;
                bool importantHooksOnly = false;
                bool anyStateChanged = false;
                IEnumerable<IDbSaveHook> processedHooks = null;

                changedHookEntries = null;

                enableHooks = _changedEntries.Any(); // hooking is meaningless without hookable entries
                if (enableHooks)
                {
                    // despite the fact that hooking can be disabled, we MUST determine if any "important" pre hook exists.
                    // If yes, but hooking is disabled, we'll trigger only the important ones.
                    importantHooksOnly = !_ctx.HooksEnabled && _hookHandler.HasImportantSaveHooks();

                    // we'll enable hooking for this unit of work only when it's generally enabled,
                    // OR we have "important" hooks in the pipeline.
                    enableHooks = importantHooksOnly || _ctx.HooksEnabled;
                }

                if (enableHooks)
                {
                    var contextType = _ctx.GetType();

                    changedHookEntries = _changedEntries
                        .Select(x => new HookedEntity(contextType, x))
                        .Where(x => x.EntityType != null && IsHookableEntityType(x.EntityType))
                        .ToArray();

                    // Regardless of validation (possible fixing validation errors too)
                    processedHooks = _hookHandler.TriggerPreSaveHooks(changedHookEntries, importantHooksOnly, out anyStateChanged);

                    if (processedHooks.Any() && changedHookEntries.Any(x => x.State == EntityState.Modified || x.State == EntityState.Added))
                    {
                        // Because at least one pre action hook has been processed,
                        // we must assume that entity properties has been changed.
                        // We need to call DetectChanges() again.
                        _ctx.ChangeTracker.DetectChanges();
                    }
                }

                if (anyStateChanged)
                {
                    // because the state of at least one entity has been changed during pre hooking
                    // we have to further reduce the set of hookable entities (for the POST hooks)
                    changedHookEntries = changedHookEntries
                        .Where(x => x.InitialState == EntityState.Added || x.InitialState == EntityState.Modified || x.InitialState == EntityState.Deleted)
                        .ToArray();
                }

                return processedHooks ?? Enumerable.Empty<IDbSaveHook>();
            }

            private IEnumerable<IDbSaveHook> PostExecute(IEnumerable<IHookedEntity> changedHookEntries)
            {
                if (changedHookEntries == null || !changedHookEntries.Any())
                    return Enumerable.Empty<IDbSaveHook>();

                // the existence of hook entries actually implies that hooking is enabled.

                _stage = SaveStage.PostSave;

                var importantHooksOnly = !_ctx.HooksEnabled && _hookHandler.HasImportantSaveHooks();

                return _hookHandler.TriggerPostSaveHooks(changedHookEntries, importantHooksOnly);
            }

            public void Dispose()
            {
                _ctx = null;
                _hookHandler = null;
                _changedEntries = null;
            }
        }
    }
}
