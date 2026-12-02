using System;
using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Data;
using SmartStore.Services.Customers;
using SmartStore.Services.Security;

namespace SmartStore.Services.Tests.Security
{
    /// <summary>
    /// <see cref="AclService.HasActiveAcl"/> on SQLite in-memory, with a context per call like a request and one shared cache like the app's.
    /// </summary>
    [TestFixture]
    public class AclServiceTests
    {
        private SqliteConnection _connection;
        private ICacheManager _cache;
        private CommandCounter _counter;
        private int _roleId;

        private sealed class CommandCounter : DbCommandInterceptor
        {
            public int AclQueries;

            public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
            {
                if (command.CommandText.Contains("\"AclRecord\""))
                    AclQueries++;
                return result;
            }
        }

        [SetUp]
        public void SetUp()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            _cache = new MemoryCacheManager(new Work<ICacheScopeAccessor>(_ => new CacheScopeAccessor()));
            _counter = new CommandCounter();

            using var ctx = CreateContext();
            // SQLite index names are database-wide, while SQL Server's (and the model's) are per table.
            var script = Regex.Replace(ctx.Database.GenerateCreateScript(), "INDEX \"([^\"]+)\" ON \"([^\"]+)\"", "INDEX \"$2_$1\" ON \"$2\"");
            ctx.Database.ExecuteSqlRaw(script);

            var role = new CustomerRole { Name = "Registered", SystemName = SystemCustomerRoleNames.Registered, Active = true };
            ctx.Set<CustomerRole>().Add(role);
            ctx.SaveChanges();
            _roleId = role.Id;
        }

        [TearDown]
        public void TearDown()
        {
            (_cache as IDisposable)?.Dispose();
            _connection.Dispose();
        }

        private SmartObjectContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<SmartObjectContext>()
                .UseSqlite(_connection)
                .AddInterceptors(_counter)
                .Options;

            var ctx = new SmartObjectContext(options);
            var metadata = HookMetadata.Create<AclRecordHook, SmartObjectContext>(typeof(AclRecord));
            ctx.DbHookHandler = new DefaultDbHookHandler(new[] { new Lazy<IDbSaveHook, HookMetadata>(() => new AclRecordHook(_cache), metadata) });
            return ctx;
        }

        private AclService CreateService(SmartObjectContext ctx)
        {
            return new AclService(_cache, new Work<IWorkContext>(_ => null), new EfRepository<AclRecord>(ctx), new Work<ICustomerService>(_ => null));
        }

        private bool HasActiveAcl(out int aclQueries)
        {
            using var ctx = CreateContext();
            var before = _counter.AclQueries;
            var result = CreateService(ctx).HasActiveAcl;
            aclQueries = _counter.AclQueries - before;
            return result;
        }

        [Test]
        public void HasActiveAcl_is_cached_across_requests_and_refreshes_when_AclRecords_change()
        {
            Assert.That(HasActiveAcl(out var queries), Is.False);
            Assert.That(queries, Is.EqualTo(1), "first request reads the database");

            Assert.That(HasActiveAcl(out queries), Is.False);
            Assert.That(queries, Is.Zero, "second request is served from the cache");

            // Insert through the repository, as CategoryService.InheritAclIntoChildren does, not through AclService.
            var record = new AclRecord { EntityName = "Category", EntityId = 1, CustomerRoleId = _roleId };
            using (var ctx = CreateContext())
            {
                new EfRepository<AclRecord>(ctx).Insert(record);
            }

            Assert.That(HasActiveAcl(out queries), Is.True, "an insert clears the cached flag");
            Assert.That(queries, Is.EqualTo(1));
            Assert.That(HasActiveAcl(out queries), Is.True);
            Assert.That(queries, Is.Zero);

            // SoftDeletableHook idles the records of a soft-deleted entity.
            using (var ctx = CreateContext())
            {
                var repo = new EfRepository<AclRecord>(ctx);
                var stored = repo.GetById(record.Id);
                stored.IsIdle = true;
                repo.Update(stored);
            }

            Assert.That(HasActiveAcl(out _), Is.False, "an update clears the cached flag");
        }
    }
}
