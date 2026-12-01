using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using EntityState = SmartStore.Core.Data.EntityState;

namespace SmartStore.Core.Tests.Data.Hooks
{
    /// <summary>
    /// An EF Core in-memory context that tracks the entities the hook tests use,
    /// so the tests run against real <see cref="Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry"/> objects.
    /// Related entity types are left out of the model; the hook tests don't need relationships.
    /// </summary>
    internal class HookTestDbContext : DbContext
    {
        private static readonly Type[] _entityTypes = { typeof(Product), typeof(Category), typeof(Currency), typeof(GenericAttribute) };

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseInMemoryDatabase(nameof(HookTestDbContext));
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var type in _entityTypes)
            {
                modelBuilder.Entity(type);
            }

            // Drop entity types that convention discovery reached through navigations.
            foreach (var type in modelBuilder.Model.GetEntityTypes().Select(x => x.ClrType).Except(_entityTypes).ToList())
            {
                modelBuilder.Ignore(type);
            }
        }

        private int _lastId;

        public IHookedEntity CreateHookedEntity<T>(EntityState state) where T : BaseEntity, new()
        {
            var entry = Entry(new T { Id = ++_lastId });
            entry.State = state.ToEfState();
            return new HookedEntity(typeof(IDbContext), entry);
        }
    }
}
