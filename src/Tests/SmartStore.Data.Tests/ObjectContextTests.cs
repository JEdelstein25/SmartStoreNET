using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Directory;
using EntityState = SmartStore.Core.Data.EntityState;

namespace SmartStore.Data.Tests
{
    /// <summary>
    /// The EF Core context's save-hook pipeline, entity states and lazy loading, on SQLite in-memory.
    /// #114 runs the persistence tests on SQL Server and PostgreSQL.
    /// </summary>
    [TestFixture]
    public class ObjectContextTests
    {
        private SqliteConnection _connection;
        private RecordingHook _hook;

        [SetUp]
        public void SetUp()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            _hook = new RecordingHook();

            using var ctx = CreateContext();
            // SQLite index names are database-wide, while SQL Server's (and the model's) are per table.
            var script = Regex.Replace(ctx.Database.GenerateCreateScript(), "INDEX \"([^\"]+)\" ON \"([^\"]+)\"", "INDEX \"$2_$1\" ON \"$2\"");
            ctx.Database.ExecuteSqlRaw(script);
        }

        [TearDown]
        public void TearDown()
        {
            _connection.Dispose();
        }

        private SmartObjectContext CreateContext(bool withHooks = true)
        {
            var options = new DbContextOptionsBuilder<SmartObjectContext>()
                .UseSqlite(_connection)
                // As SqlServerDataProvider and PostgreSqlDataProvider configure it.
                .UseLazyLoadingProxies(o => o.IgnoreNonVirtualNavigations())
                .Options;

            var ctx = new SmartObjectContext(options);
            if (withHooks)
            {
                // A new handler per context, as per request in the app: it skips entities it already hooked.
                var metadata = new HookMetadata
                {
                    HookedType = typeof(BaseEntity),
                    ImplType = typeof(RecordingHook),
                    DbContextType = typeof(SmartObjectContext)
                };
                ctx.DbHookHandler = new DefaultDbHookHandler(new[] { new Lazy<IDbSaveHook, HookMetadata>(() => _hook, metadata) });
            }

            return ctx;
        }

        private int SeedCountry(params string[] provinces)
        {
            using var ctx = CreateContext(withHooks: false);
            var country = new Country { Name = "Germany", TwoLetterIsoCode = "DE" };
            foreach (var name in provinces)
            {
                country.StateProvinces.Add(new StateProvince { Name = name });
            }

            ctx.Set<Country>().Add(country);
            ctx.SaveChanges();
            return country.Id;
        }

        [Test]
        public void Pre_save_hook_modifies_entity_and_post_save_hook_sees_saved_id()
        {
            _hook.OnPre = e => ((Country)e.Entity).ThreeLetterIsoCode = "DEU";

            using (var ctx = CreateContext())
            {
                new EfRepository<Country>(ctx).Insert(new Country { Name = "Germany" });
            }

            var pre = _hook.Pre.Single();
            var post = _hook.Post.Single();
            Assert.That(pre.State, Is.EqualTo(EntityState.Added));
            Assert.That(pre.Id, Is.EqualTo(0), "Pre hook runs before the insert");
            Assert.That(post.State, Is.EqualTo(EntityState.Added), "Post hooks get the state from before the save");
            Assert.That(post.Id, Is.GreaterThan(0));

            using var check = CreateContext(withHooks: false);
            Assert.That(check.Set<Country>().AsNoTracking().Single(x => x.Id == post.Id).ThreeLetterIsoCode, Is.EqualTo("DEU"));
        }

        [Test]
        public async Task Pre_save_hook_change_to_modified_entity_is_saved_async()
        {
            var id = SeedCountry();
            _hook.OnPre = e => ((Country)e.Entity).DisplayOrder = 7;

            using (var ctx = CreateContext())
            {
                var country = ctx.Set<Country>().Single(x => x.Id == id);
                country.Published = true;
                await ctx.SaveChangesAsync();
            }

            Assert.That(_hook.Pre.Single().State, Is.EqualTo(EntityState.Modified));
            Assert.That(_hook.Pre.Single().PublishedModified, Is.True);
            Assert.That(_hook.Post.Single().State, Is.EqualTo(EntityState.Modified));

            using var check = CreateContext(withHooks: false);
            var saved = check.Set<Country>().AsNoTracking().Single(x => x.Id == id);
            Assert.That(saved.Published, Is.True);
            Assert.That(saved.DisplayOrder, Is.EqualTo(7));
        }

        [Test]
        public void HooksEnabled_false_skips_pre_and_post_hooks()
        {
            _hook.OnPre = e => ((Country)e.Entity).ThreeLetterIsoCode = "XXX";

            int id;
            using (var ctx = CreateContext())
            {
                ctx.HooksEnabled = false;
                var country = new Country { Name = "Germany" };
                new EfRepository<Country>(ctx).Insert(country);
                id = country.Id;
            }

            Assert.That(_hook.Pre, Is.Empty);
            Assert.That(_hook.Post, Is.Empty);

            using var check = CreateContext(withHooks: false);
            Assert.That(check.Set<Country>().AsNoTracking().Single(x => x.Id == id).ThreeLetterIsoCode, Is.Null);
        }

        [Test]
        public void Hooks_see_deleted_state_for_entity_and_cascade_deleted_dependents()
        {
            var id = SeedCountry("Bavaria", "Saxony");

            using (var ctx = CreateContext())
            {
                var country = ctx.Set<Country>().Single(x => x.Id == id);
                // Lazy loading tracks the dependents, so EF Core cascades the delete to them in the change tracker.
                Assert.That(country.StateProvinces, Has.Count.EqualTo(2));
                new EfRepository<Country>(ctx).Delete(country);
            }

            Assert.That(_hook.Pre.Select(x => (x.Type, x.State)), Is.EquivalentTo(new[]
            {
                (typeof(Country), EntityState.Deleted),
                (typeof(StateProvince), EntityState.Deleted),
                (typeof(StateProvince), EntityState.Deleted)
            }));
            Assert.That(_hook.Post.Select(x => (x.Type, x.State)), Is.EquivalentTo(_hook.Pre.Select(x => (x.Type, x.State))));

            using var check = CreateContext(withHooks: false);
            Assert.That(check.Set<StateProvince>().Count(), Is.EqualTo(0));
        }

        [Test]
        public void ChangeState_maps_core_states_to_ef_states()
        {
            var id = SeedCountry();

            using var ctx = CreateContext();
            var country = ctx.Set<Country>().Single(x => x.Id == id);

            ctx.ChangeState(country, EntityState.Modified);
            Assert.That(ctx.Entry(country).State, Is.EqualTo(Microsoft.EntityFrameworkCore.EntityState.Modified));

            ctx.ChangeState(country, EntityState.Detached);
            Assert.That(ctx.Entry(country).State, Is.EqualTo(Microsoft.EntityFrameworkCore.EntityState.Detached));
        }

        [Test]
        public void Modified_properties_report_original_values()
        {
            var id = SeedCountry();

            using var ctx = CreateContext();
            var country = ctx.Set<Country>().Single(x => x.Id == id);
            Assert.That(ctx.IsModified(country), Is.False);

            country.Name = "Austria";

            Assert.That(ctx.IsModified(country), Is.True);
            Assert.That(ctx.TryGetModifiedProperty(country, nameof(Country.Name), out var original), Is.True);
            Assert.That(original, Is.EqualTo("Germany"));
            Assert.That(ctx.GetModifiedProperties(country).Keys, Is.EquivalentTo(new[] { nameof(Country.Name) }));
        }

        [Test]
        public void Lazy_loading_works_through_proxies()
        {
            SeedCountry("Bavaria");

            using (var ctx = CreateContext())
            {
                var province = ctx.Set<StateProvince>().Single();
                Assert.That(province.GetType(), Is.Not.EqualTo(typeof(StateProvince)), "Queries return Castle proxies");
                Assert.That(province.GetUnproxiedType(), Is.EqualTo(typeof(StateProvince)));
                Assert.That(province.Country?.Name, Is.EqualTo("Germany"));

                // Hooks see the unproxied type.
                province.Published = true;
                ctx.SaveChanges();
                Assert.That(_hook.Pre.Single().Type, Is.EqualTo(typeof(StateProvince)));
            }

            using (var ctx = CreateContext())
            {
                ctx.LazyLoadingEnabled = false;
                Assert.That(ctx.Set<StateProvince>().Single().Country, Is.Null);
            }

            using (var ctx = CreateContext())
            {
                var created = new EfRepository<Country>(ctx).Create();
                Assert.That(created.GetUnproxiedType(), Is.EqualTo(typeof(Country)));
                Assert.That(created.GetType(), Is.Not.EqualTo(typeof(Country)), "Create() returns a proxy when proxy creation is enabled");
            }
        }

        private record HookCall(Type Type, EntityState State, int Id, bool PublishedModified);

        private class RecordingHook : IDbSaveHook
        {
            public List<HookCall> Pre { get; } = new();
            public List<HookCall> Post { get; } = new();
            public Action<IHookedEntity> OnPre { get; set; }

            public void OnBeforeSave(IHookedEntity entry)
            {
                Pre.Add(Record(entry));
                OnPre?.Invoke(entry);
            }

            public void OnAfterSave(IHookedEntity entry)
            {
                Post.Add(Record(entry));
            }

            private static HookCall Record(IHookedEntity entry)
                => new(entry.EntityType, entry.InitialState, entry.Entity.Id,
                    entry.Entity is Country or StateProvince && entry.InitialState == EntityState.Modified && entry.IsPropertyModified("Published"));

            public void OnBeforeSaveCompleted() { }
            public void OnAfterSaveCompleted() { }
        }
    }
}
