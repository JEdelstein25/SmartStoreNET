using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using SmartStore.Core;

#pragma warning disable EF1001 // LazyLoader and ILazyLoaderFactory are EF Core internals; they are the only hook into lazy loading.

namespace SmartStore.Data
{
    public static class LazyLoadingDbContextOptionsBuilderExtensions
    {
        /// <summary>
        /// Lazy loading as in EF6: through proxies, also for entities from untracked queries while their context lives.
        /// Once the context is disposed, EF Core throws for LazyLoadOnDisposedContextWarning by default, as EF6 threw.
        /// </summary>
        public static TBuilder UseSmartLazyLoading<TBuilder>(this TBuilder builder) where TBuilder : DbContextOptionsBuilder
        {
            builder
                // Some navigations, e.g. Product.SampleDownload, are not virtual and therefore never lazy-loaded, as in EF6.
                .UseLazyLoadingProxies(o => o.IgnoreNonVirtualNavigations())
                .ReplaceService<ILazyLoaderFactory, UntrackedLazyLoaderFactory>();

            return builder;
        }
    }

    /// <summary>
    /// EF Core cannot load a reference of an untracked entity whose foreign key is a shadow property
    /// (e.g. Customer.BillingAddress over BillingAddress_Id), because no-tracking queries do not keep shadow values.
    /// This loader queries such a reference through the entity's key instead; everything else is EF Core's <see cref="LazyLoader"/>.
    /// </summary>
    internal class UntrackedLazyLoader : LazyLoader
    {
        private QueryTrackingBehavior? _queryTrackingBehavior;
        private bool _detachedOrDisposed;

        public UntrackedLazyLoader(ICurrentDbContext currentContext, IDiagnosticsLogger<DbLoggerCategory.Infrastructure> logger)
            : base(currentContext, logger)
        {
        }

        public override void Injected(DbContext context, object entity, QueryTrackingBehavior? queryTrackingBehavior, ITypeBase structuralType)
        {
            _queryTrackingBehavior = queryTrackingBehavior;
            base.Injected(context, entity, queryTrackingBehavior, structuralType);
        }

        public override void Load(object entity, [CallerMemberName] string navigationName = "")
        {
            var navigation = FindUntrackedShadowReference(entity, navigationName);
            if (navigation == null)
            {
                base.Load(entity, navigationName);
                return;
            }

            SetReference(entity, navigation, Query(entity, navigation).FirstOrDefault());
        }

        public override async Task LoadAsync(object entity, CancellationToken cancellationToken = default, [CallerMemberName] string navigationName = "")
        {
            var navigation = FindUntrackedShadowReference(entity, navigationName);
            if (navigation == null)
            {
                await base.LoadAsync(entity, cancellationToken, navigationName);
                return;
            }

            SetReference(entity, navigation, await Query(entity, navigation).FirstOrDefaultAsync(cancellationToken));
        }

        public override void Dispose()
        {
            _detachedOrDisposed = true;
            base.Dispose();
        }

        public override void Attaching(DbContext context, IEntityType entityType, object entity)
        {
            _detachedOrDisposed = false;
            base.Attaching(context, entityType, entity);
        }

        /// <summary>
        /// The navigation when it is a lazy reference that EF Core cannot load because the entity is untracked
        /// and the foreign key on it is a shadow property. Otherwise null, also when EF Core would not load at all.
        /// </summary>
        private INavigation FindUntrackedShadowReference(object entity, string navigationName)
        {
            // A disposed context or a detached entity: EF Core decides (and throws for the disposed context).
            if (_detachedOrDisposed || Context == null || !Context.ChangeTracker.LazyLoadingEnabled || IsLoaded(entity, navigationName) || entity is not BaseEntity)
            {
                return null;
            }

            var entry = Context.Entry(entity);
            if (entry.State != EntityState.Detached)
            {
                return null;
            }

            var navigation = entry.Metadata.FindNavigation(navigationName);
            if (navigation == null
                || navigation.IsCollection
                || !navigation.IsOnDependent
                || !navigation.LazyLoadingEnabled
                || !navigation.ForeignKey.Properties.Any(x => x.IsShadowProperty()))
            {
                return null;
            }

            return navigation;
        }

        private IQueryable<object> Query(object entity, INavigation navigation)
        {
            var method = typeof(UntrackedLazyLoader)
                .GetMethod(nameof(QueryReference), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .MakeGenericMethod(navigation.DeclaringEntityType.ClrType, navigation.TargetEntityType.ClrType);

            return (IQueryable<object>)method.Invoke(null, new object[] { Context, ((BaseEntity)entity).Id, navigation.Name, _queryTrackingBehavior });
        }

        private static IQueryable<object> QueryReference<TEntity, TTarget>(DbContext context, int id, string navigationName, QueryTrackingBehavior? trackingBehavior)
            where TEntity : BaseEntity
            where TTarget : class
        {
            var query = context.Set<TEntity>().Where(x => x.Id == id).Select(x => EF.Property<TTarget>(x, navigationName));

            // The loaded entity stays untracked like its owner, so it lazy-loads the same way.
            return trackingBehavior == QueryTrackingBehavior.NoTrackingWithIdentityResolution
                ? query.AsNoTrackingWithIdentityResolution()
                : query.AsNoTracking();
        }

        private void SetReference(object entity, INavigation navigation, object value)
        {
            // The proxy intercepts only the getter, so setting the property just stores the value.
            navigation.PropertyInfo.SetValue(entity, value);
            SetLoaded(entity, navigation.Name);
        }
    }

    internal class UntrackedLazyLoaderFactory : ILazyLoaderFactory
    {
        private readonly ICurrentDbContext _currentContext;
        private readonly IDiagnosticsLogger<DbLoggerCategory.Infrastructure> _logger;
        private readonly List<ILazyLoader> _loaders = new();

        public UntrackedLazyLoaderFactory(ICurrentDbContext currentContext, IDiagnosticsLogger<DbLoggerCategory.Infrastructure> logger)
        {
            _currentContext = currentContext;
            _logger = logger;
        }

        public ILazyLoader Create()
        {
            var loader = new UntrackedLazyLoader(_currentContext, _logger);
            _loaders.Add(loader);
            return loader;
        }

        public void Dispose()
        {
            foreach (var loader in _loaders)
            {
                loader.Dispose();
            }

            _loaders.Clear();
        }

        public void ResetState() => Dispose();

        public Task ResetStateAsync(CancellationToken cancellationToken = default)
        {
            Dispose();
            return Task.CompletedTask;
        }
    }
}
