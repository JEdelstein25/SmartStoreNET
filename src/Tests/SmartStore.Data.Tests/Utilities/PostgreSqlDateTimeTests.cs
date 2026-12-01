using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Data.Tests.Utilities
{
    /// <summary>
    /// On PostgreSQL, DateTime columns are timestamp without time zone, which Npgsql refuses Kind=Utc values for.
    /// ObjectContextBase converts every DateTime and DateTime? to Kind=Unspecified without shifting the time.
    /// </summary>
    [TestFixture]
    public class PostgreSqlDateTimeTests
    {
        [Test]
        public void Every_DateTime_property_has_the_unspecified_kind_converter()
        {
            // Building the model does not connect.
            var builder = new DbContextOptionsBuilder<SmartObjectContext>();
            new PostgreSqlDataProvider().ConfigureDbContext(builder, "Host=localhost;Database=model_only");
            using var ctx = new SmartObjectContext(builder.Options);

            var properties = ctx.Model.GetEntityTypes()
                .SelectMany(x => x.GetProperties())
                .Where(x => x.ClrType == typeof(DateTime) || x.ClrType == typeof(DateTime?))
                .ToList();

            Assert.That(properties.Any(x => x.ClrType == typeof(DateTime?)), Is.True);
            var converter = properties.Select(x => x.GetValueConverter()).First();
            Assert.That(converter, Is.Not.Null);

            var utc = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc);
            var stored = (DateTime)converter.ConvertToProvider(utc);
            Assert.That(stored.Kind, Is.EqualTo(DateTimeKind.Unspecified));
            Assert.That(stored.Ticks, Is.EqualTo(utc.Ticks), "The time must not be converted");

            Assert.Multiple(() =>
            {
                foreach (var p in properties)
                {
                    Assert.That(p.GetValueConverter(), Is.Not.Null, $"{p.DeclaringType.DisplayName()}.{p.Name}");
                    Assert.That(p.GetColumnType(), Is.EqualTo("timestamp without time zone"), $"{p.DeclaringType.DisplayName()}.{p.Name}");
                }
            });
        }

        [Test]
        public void Utc_values_are_saved_and_found_by_linq_filters()
        {
            if (Environment.GetEnvironmentVariable("SMARTSTORE_TEST_DB")?.Trim().ToLowerInvariant() != "postgres")
            {
                Assert.Ignore("PostgreSQL only: set SMARTSTORE_TEST_DB=postgres.");
            }

            using var db = UtilitiesTestDatabase.Create();
            var now = DateTime.UtcNow;
            // timestamp keeps microseconds; drop the last tick digit so the round trip compares exactly.
            now = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
            int id;

            using (var ctx = db.CreateContext())
            {
                var product = new Product { Name = "utc", CreatedOnUtc = now, UpdatedOnUtc = now, AvailableStartDateTimeUtc = now };
                ctx.Set<Product>().Add(product);
                ctx.SaveChanges();
                id = product.Id;
            }

            using (var ctx = db.CreateContext())
            {
                var found = ctx.Set<Product>().AsNoTracking()
                    .Where(x => x.UpdatedOnUtc == now && x.AvailableStartDateTimeUtc >= now.AddSeconds(-1))
                    .Select(x => new { x.Id, x.UpdatedOnUtc, x.AvailableStartDateTimeUtc })
                    .Single();

                Assert.That(found.Id, Is.EqualTo(id));
                Assert.That(found.UpdatedOnUtc.Kind, Is.EqualTo(DateTimeKind.Unspecified), "Read back as Unspecified, like SQL Server's datetime");
                Assert.That(found.UpdatedOnUtc.Ticks, Is.EqualTo(now.Ticks));
                Assert.That(found.AvailableStartDateTimeUtc.Value.Ticks, Is.EqualTo(now.Ticks));
                Assert.That(ctx.Set<Product>().Count(x => x.UpdatedOnUtc > now), Is.EqualTo(0));
            }
        }
    }
}
