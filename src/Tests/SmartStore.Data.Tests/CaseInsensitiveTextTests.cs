using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Seo;

namespace SmartStore.Data.Tests
{
    /// <summary>
    /// Text comparisons ignore case on both providers: SQL Server through its default collation, PostgreSQL through
    /// <see cref="ObjectContextBase.PostgreSqlCaseInsensitiveCollation"/> (decision #128, risk #124).
    /// </summary>
    public class CaseInsensitiveTextTests : PersistenceTest
    {
        private string _email;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();

            // Unique per test, so the tests do not depend on each other's rows.
            _email = $"John.Doe.{Guid.NewGuid():N}@Example.com";
            context.Set<Customer>().Add(new Customer
            {
                CustomerGuid = Guid.NewGuid(),
                Email = _email,
                Username = _email,
                CreatedOnUtc = DateTime.UtcNow,
                LastActivityDateUtc = DateTime.UtcNow
            });
            context.SaveChanges();
            ReloadContext();
        }

        [Test]
        public void Equality_ignores_case()
        {
            var lookup = _email.ToUpperInvariant();
            Assert.That(lookup, Is.Not.EqualTo(_email));

            var customer = context.Set<Customer>().SingleOrDefault(x => x.Email == lookup);

            Assert.That(customer?.Email, Is.EqualTo(_email));
        }

        [Test]
        public void Equality_still_respects_accents()
        {
            var lookup = _email.Replace("Doe", "Doé");

            Assert.That(context.Set<Customer>().Any(x => x.Email == lookup), Is.False);
        }

        [Test]
        public void Like_and_StartsWith_ignore_case()
        {
            var prefix = _email.Substring(0, _email.IndexOf('@')).ToLowerInvariant();

            Assert.That(context.Set<Customer>().Count(x => EF.Functions.Like(x.Email, prefix + "@EXAMPLE.%")), Is.EqualTo(1));
            Assert.That(context.Set<Customer>().Count(x => x.Email.StartsWith(prefix.ToUpperInvariant())), Is.EqualTo(1));
        }

        [Test]
        public void Contains_ignores_case()
        {
            var part = _email.Substring(5, 20).ToUpperInvariant();

            Assert.That(context.Set<Customer>().Count(x => x.Email.Contains(part)), Is.EqualTo(1));
        }

        [Test]
        public void Unique_index_treats_values_differing_only_in_case_as_duplicates()
        {
            var slug = "case-test-" + Guid.NewGuid().ToString("N");
            context.Set<UrlRecord>().Add(new UrlRecord { EntityName = "Product", EntityId = 1, Slug = slug, IsActive = true });
            context.SaveChanges();
            ReloadContext();

            context.Set<UrlRecord>().Add(new UrlRecord { EntityName = "Product", EntityId = 2, Slug = slug.ToUpperInvariant(), IsActive = true });

            var ex = Assert.Throws<DbUpdateException>(() => context.SaveChanges());
            Assert.That(ex.InnerException?.Message, Does.Contain("IX_UrlRecord_Slug"));
        }
    }
}
