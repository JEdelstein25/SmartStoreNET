using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Tests
{
    /// <summary>
    /// DateTime.UtcNow and DateTime.Now written inline in a query run on the database server. On PostgreSQL they must be
    /// timestamp without time zone like the DateTime columns, not now()'s timestamptz (#202).
    /// </summary>
    public class DateTimeQueryTests : PersistenceTest
    {
        private string _tag;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();

            // One row saved a minute before now and one a minute after, so the filters only depend on the clock to the minute.
            _tag = "now-" + Guid.NewGuid().ToString("N");
            var now = DateTime.UtcNow;
            context.Set<Product>().AddRange(
                new Product { Name = _tag + "-past", CreatedOnUtc = now, UpdatedOnUtc = now.AddMinutes(-1) },
                new Product { Name = _tag + "-future", CreatedOnUtc = now, UpdatedOnUtc = now.AddMinutes(1) });
            context.SaveChanges();
            ReloadContext();
        }

        [Test]
        public void Inline_UtcNow_filter_compares_with_saved_utc_values()
        {
            var query = context.Set<Product>()
                .Where(x => x.Name.StartsWith(_tag) && x.UpdatedOnUtc < DateTime.UtcNow)
                .Select(x => x.Name);

            Assert.That(query.ToList(), Is.EqualTo(new[] { _tag + "-past" }));

            var sql = query.ToQueryString();
            AssertNoTimeZoneType(sql);
            if (context.Database.IsNpgsql())
            {
                // The test server runs on UTC, so the rows alone would not tell UTC from the server's local time.
                Assert.That(sql, Does.Contain("now() AT TIME ZONE 'UTC'"));
            }
        }

        [Test]
        public void Inline_Now_filter_runs_on_the_server()
        {
            // Now is the database server's local time, like GETDATE() on SQL Server; the test servers run on UTC.
            var query = context.Set<Product>()
                .Where(x => x.Name.StartsWith(_tag) && x.UpdatedOnUtc < DateTime.Now)
                .Select(x => x.Name);

            Assert.That(query.ToList(), Has.Member(_tag + "-past"));
            AssertNoTimeZoneType(query.ToQueryString());
        }

        private void AssertNoTimeZoneType(string sql)
        {
            if (context.Database.IsNpgsql())
            {
                Assert.That(sql, Does.Not.Contain("timestamptz").IgnoreCase.And.Not.Contain("with time zone").IgnoreCase, sql);
            }
        }
    }
}
