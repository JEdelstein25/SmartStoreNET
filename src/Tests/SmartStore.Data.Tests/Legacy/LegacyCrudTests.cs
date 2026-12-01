using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using NUnit.Framework;
using SmartStore.Data.Setup;

namespace SmartStore.Data.Tests.Legacy
{
    /// <summary>
    /// Opens an empty 4.2 database, built from the legacy schema fixture, with SmartObjectContext and inserts, reads, updates
    /// and deletes one row in every entity set of the model, the many-to-many join tables included. The schema must be
    /// identical before and after.
    /// </summary>
    [TestFixture]
    public class LegacyCrudTests
    {
        private static readonly DateTime _date = new(2021, 3, 4, 5, 6, 7);

        private LegacyDatabase _db;
        private readonly Dictionary<string, object[]> _sharedRows = new();
        private readonly HashSet<string> _creating = new();
        private int _seed = 1000;

        [OneTimeSetUp]
        public void SetUp()
        {
            _db = LegacyDatabase.CreateFromFixture();
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            _db?.Dispose();
        }

        [Test]
        public void Can_insert_read_update_and_delete_a_row_in_every_entity_set_without_schema_changes()
        {
            var before = _db.SchemaSnapshot();

            using (var ctx = _db.CreateContext())
            {
                LegacySchemaCheck.EnsureAtHead(ctx.Database.GetDbConnection(), LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId);
            }

            List<IEntityType> entityTypes;
            using (var ctx = _db.CreateContext())
            {
                entityTypes = ctx.Model.GetEntityTypes()
                    .Where(x => !x.IsOwned() && x.GetTableName() != null && !x.ClrType.IsAbstract)
                    .OrderBy(x => x.Name, StringComparer.Ordinal)
                    .ToList();
            }

            var failures = new List<string>();
            var joinTables = new List<string>();
            var notUpdated = new List<string>();

            foreach (var entityType in entityTypes)
            {
                try
                {
                    if (IsJoinTable(entityType))
                        joinTables.Add(entityType.GetTableName());

                    if (!RoundTrip(entityType))
                        notUpdated.Add(entityType.GetTableName());
                }
                catch (Exception ex)
                {
                    failures.Add($"{entityType.DisplayName()}: {ex.GetBaseException().Message}");
                }
            }

            TestContext.Progress.WriteLine($"Round-tripped {entityTypes.Count - failures.Count} of {entityTypes.Count} entity sets, {joinTables.Count} of them join tables.");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));

            // The 11 many-to-many tables EF6 mapped implicitly. Their rows are only keys, so they cannot be updated.
            Assert.That(joinTables, Has.Count.EqualTo(11), string.Join(", ", joinTables));
            Assert.That(notUpdated, Is.EquivalentTo(joinTables));

            // CustomerContent (table-per-type, with the 13 key-name differences) and all six subtypes.
            Assert.That(entityTypes.Select(x => x.GetTableName()), Is.SupersetOf(new[]
            {
                "CustomerContent", "BlogComment", "ForumPostVote", "NewsComment", "PollVotingRecord", "ProductReview", "ProductReviewHelpfulness"
            }));

            Assert.That(_db.SchemaSnapshot(), Is.EqualTo(before));
        }

        /// <summary>
        /// Inserts, reads, updates and deletes one row of <paramref name="entityType"/>, each step in a new context.
        /// Returns false when the row has no column besides its keys to update.
        /// </summary>
        private bool RoundTrip(IEntityType entityType)
        {
            // New principals of its own, so the row cannot collide with a shared row of the same type on a unique index.
            var key = Insert(entityType, sharedPrincipals: false, out var values);

            using (var ctx = _db.CreateContext())
            {
                var entity = Find(ctx, entityType, key);
                if (entity == null)
                    throw new InvalidOperationException("Inserted row not found.");
                AssertValues(ctx.Entry(entity), values);
            }

            var updatable = entityType.GetProperties().FirstOrDefault(p => IsScalarToSet(p) && !p.IsKey());
            if (updatable != null)
            {
                object newValue;
                using (var ctx = _db.CreateContext())
                {
                    var entry = ctx.Entry(Find(ctx, entityType, key));
                    newValue = NewValue(updatable, entry.Property(updatable.Name).CurrentValue);
                    entry.Property(updatable.Name).CurrentValue = newValue;
                    if (ctx.SaveChanges() == 0)
                        throw new InvalidOperationException($"Updating {updatable.Name} saved nothing.");
                }

                using (var ctx = _db.CreateContext())
                {
                    AssertValues(ctx.Entry(Find(ctx, entityType, key)), new() { [updatable.Name] = newValue });
                }
            }

            using (var ctx = _db.CreateContext())
            {
                ctx.Remove(Find(ctx, entityType, key));
                ctx.SaveChanges();
            }

            using (var ctx = _db.CreateContext())
            {
                if (Find(ctx, entityType, key) != null)
                    throw new InvalidOperationException("Deleted row still found.");
            }

            return updatable != null;
        }

        /// <summary>
        /// Saves a new row with a value in every column, after the rows its required foreign keys point to. Returns its key.
        /// </summary>
        private object[] Insert(IEntityType entityType, bool sharedPrincipals, out Dictionary<string, object> values)
        {
            values = new Dictionary<string, object>();
            foreach (var property in entityType.GetProperties().Where(IsScalarToSet))
            {
                values[property.Name] = Value(property);
            }

            // A table-per-type subtype's key is also a foreign key to its base type's row, which EF Core inserts in the same save.
            foreach (var fk in entityType.GetForeignKeys().Where(x => (x.IsRequired || x.Properties.Any(p => !p.IsNullable)) && !x.PrincipalEntityType.IsAssignableFrom(entityType)))
            {
                var principalKey = sharedPrincipals ? SharedRow(fk.PrincipalEntityType) : Insert(Concrete(fk.PrincipalEntityType), true, out _);
                var principalPk = fk.PrincipalEntityType.FindPrimaryKey().Properties.ToList();
                for (var i = 0; i < fk.Properties.Count; i++)
                {
                    values[fk.Properties[i].Name] = principalKey[principalPk.IndexOf(fk.PrincipalKey.Properties[i])];
                }
            }

            using var ctx = _db.CreateContext();
            object entity;
            if (IsJoinTable(entityType))
            {
                entity = new Dictionary<string, object>(values);
                ctx.Set<Dictionary<string, object>>(entityType.Name).Add((Dictionary<string, object>)entity);
            }
            else
            {
                entity = Activator.CreateInstance(entityType.ClrType, nonPublic: true);
                ctx.Add(entity);
                var entry = ctx.Entry(entity);
                foreach (var (name, value) in values)
                {
                    entry.Property(name).CurrentValue = value;
                }

                // Two mapped properties can share one backing field, such as ExportDeployment.HttpTransmissionType and
                // HttpTransmissionTypeId, both columns of the legacy table; the row must hold what the entity holds.
                foreach (var name in values.Keys.ToList())
                {
                    values[name] = entry.Property(name).CurrentValue;
                }
            }

            ctx.SaveChanges();

            var saved = ctx.Entry(entity);
            return entityType.FindPrimaryKey().Properties.Select(p => saved.Property(p.Name).CurrentValue).ToArray();
        }

        private object[] SharedRow(IEntityType entityType)
        {
            entityType = Concrete(entityType);
            if (_sharedRows.TryGetValue(entityType.Name, out var key))
                return key;

            if (!_creating.Add(entityType.Name))
                throw new InvalidOperationException($"Required foreign keys form a cycle through {entityType.DisplayName()}.");

            key = Insert(entityType, sharedPrincipals: true, out _);
            _creating.Remove(entityType.Name);
            return _sharedRows[entityType.Name] = key;
        }

        private static IEntityType Concrete(IEntityType entityType)
            => entityType.ClrType.IsAbstract ? entityType.GetDerivedTypes().First(x => !x.ClrType.IsAbstract) : entityType;

        private static object Find(SmartObjectContext ctx, IEntityType entityType, object[] key)
            => IsJoinTable(entityType)
                ? ctx.Set<Dictionary<string, object>>(entityType.Name).Find(key)
                : ctx.Find(entityType.ClrType, key);

        private static bool IsJoinTable(IEntityType entityType) => entityType.HasSharedClrType;

        /// <summary>
        /// Columns the test writes itself: all but foreign keys, which point to real rows, and generated values such as identities.
        /// </summary>
        private static bool IsScalarToSet(IProperty property)
            => !property.IsForeignKey() && property.ValueGenerated == ValueGenerated.Never && !property.IsShadowProperty();

        private static void AssertValues(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry, Dictionary<string, object> expected)
        {
            foreach (var (name, value) in expected)
            {
                var actual = entry.Property(name).CurrentValue;
                if (actual is string s && value is string)
                    actual = s.TrimEnd();

                var equal = actual is byte[] a && value is byte[] b ? a.SequenceEqual(b) : Equals(actual, value);
                if (!equal)
                    throw new InvalidOperationException($"{name}: saved {value}, read {actual}.");
            }
        }

        private object Value(IProperty property)
        {
            var seed = ++_seed;
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;

            if (type == typeof(string))
            {
                // Short and unique, so it fits narrow columns and unique indexes.
                var text = ToBase36(seed);
                var max = property.GetMaxLength();
                return max.HasValue && max.Value < text.Length ? text[^max.Value..] : text;
            }

            if (type.IsEnum)
                return Enum.GetValues(type).GetValue(0);
            if (type == typeof(int))
                return seed;
            if (type == typeof(long))
                return (long)seed;
            if (type == typeof(short))
                return (short)seed;
            if (type == typeof(byte))
                return (byte)(seed % 200 + 1);
            if (type == typeof(bool))
                return true;
            if (type == typeof(decimal))
                return property.GetScale() is 0 ? 3m : 3.25m;
            if (type == typeof(double))
                return 3.5d;
            if (type == typeof(float))
                return 3.5f;
            if (type == typeof(DateTime))
                return _date;
            if (type == typeof(DateTimeOffset))
                return new DateTimeOffset(_date);
            if (type == typeof(TimeSpan))
                return TimeSpan.FromMinutes(90);
            if (type == typeof(Guid))
                return Guid.NewGuid();
            if (type == typeof(byte[]))
                return new byte[] { 1, 2, (byte)seed };

            throw new NotSupportedException($"No test value for {property.DeclaringType.DisplayName()}.{property.Name} of type {type}.");
        }

        private object NewValue(IProperty property, object current)
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(bool))
                return !(bool)current;
            if (type.IsEnum)
            {
                var values = Enum.GetValues(type);
                return values.Length > 1 ? values.GetValue(1) : values.GetValue(0);
            }
            if (type == typeof(DateTime))
                return _date.AddDays(1);
            if (type == typeof(decimal))
                return (decimal)current + 1;

            return Value(property);
        }

        private static string ToBase36(int value)
        {
            const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
            var result = "";
            do
            {
                result = digits[value % 36] + result;
                value /= 36;
            }
            while (value > 0);
            return result;
        }
    }
}
