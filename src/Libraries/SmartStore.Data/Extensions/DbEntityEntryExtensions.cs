using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SmartStore.Core.Data;
using EfState = Microsoft.EntityFrameworkCore.EntityState;

namespace SmartStore.Data
{
    public static class DbEntityEntryExtensions
    {
        public static void ReloadEntity(this EntityEntry entry)
        {
            try
            {
                entry.Reload();
            }
            catch
            {
                // Can occur when entity has been detached in the meantime
                if (entry.State == EfState.Detached)
                {
                    entry.State = EfState.Unchanged;
                    entry.Reload();
                }
            }
        }

        /// <summary>
        /// Gets a dictionary with modified properties for the specified entity
        /// </summary>
        /// <param name="entry">The entity entry instance for which to get modified properties for</param>
        /// <returns>
        /// A dictionary, where the key is the name of the modified property
        /// and the value is its ORIGINAL value (which was tracked when the entity
        /// was attached to the context the first time)
        /// Returns an empty dictionary if no modification could be detected.
        /// </returns>
        public static IDictionary<string, object> GetModifiedProperties(this EntityEntry entry, IDbContext ctx)
        {
            return GetModifiedPropertyEntries(entry, ctx).ToDictionary(k => k.Metadata.Name, v => v.OriginalValue);
        }

        /// <summary>
        /// Checks whether an entity entry has any modified property.
        /// Only entities in Modified state are scanned for changes.
        /// Merged values provided by the <see cref="Core.IMergedData"/> are ignored.
        /// </summary>
        public static bool HasChanges(this EntityEntry entry, IDbContext ctx)
        {
            return GetModifiedPropertyEntries(entry, ctx).Any();
        }

        internal static IEnumerable<PropertyEntry> GetModifiedPropertyEntries(this EntityEntry entry, IDbContext ctx)
        {
            // Be aware of the entity state. you cannot get modified properties for detached entities.
            EnsureChangesDetected(entry, ctx);

            if (entry.State != EfState.Modified)
            {
                yield break;
            }

            foreach (var prop in entry.Properties)
            {
                if (PropIsModified(prop, ctx))
                {
                    yield return prop;
                }
            }
        }

        public static bool IsPropertyModified(this EntityEntry entry, IDbContext ctx, string propertyName)
        {
            return TryGetModifiedProperty(entry, ctx, propertyName, out _);
        }

        public static bool TryGetModifiedProperty(this EntityEntry entry, IDbContext ctx, string propertyName, out object originalValue)
        {
            Guard.NotEmpty(propertyName, nameof(propertyName));

            EnsureChangesDetected(entry, ctx);

            originalValue = null;

            if (entry.State != EfState.Modified)
            {
                return false;
            }

            // EF Core's Entry.Property() throws for unknown properties; EF6 callers got false.
            if (entry.Metadata.FindProperty(propertyName) == null)
            {
                return false;
            }

            var prop = entry.Property(propertyName);
            if (PropIsModified(prop, ctx))
            {
                originalValue = prop.OriginalValue;
                return true;
            }

            return false;
        }

        private static void EnsureChangesDetected(EntityEntry entry, IDbContext ctx)
        {
            var state = entry.State;

            if (ctx.AutoDetectChangesEnabled && state == EfState.Modified)
                return;

            if ((ctx as ObjectContextBase)?.IsInSaveOperation == true)
                return;

            if (state == EfState.Unchanged || state == EfState.Modified)
            {
                // When AutoDetectChanges is off we cannot be sure whether the entity is really unchanged,
                // because no detection was performed to verify this.
                DetectChangesInProperties(entry, ctx);
            }
        }

        public static void DetectChangesInProperties(this EntityEntry entry, IDbContext ctx)
        {
            // EF Core can detect changes for a single entry.
            entry.DetectChanges();
        }

        private static bool PropIsModified(PropertyEntry prop, IDbContext ctx)
        {
            // INFO: under certain conditions IsModified returns true, even when values are equal
            // (e.g. after setting the state to Modified), so compare values when change detection is off.
            return ctx.AutoDetectChangesEnabled
                ? prop.IsModified
                : !AreEqual(prop.CurrentValue, prop.OriginalValue);
        }

        private static bool AreEqual(object cur, object orig)
        {
            if (cur == null && orig == null)
                return true;

            return orig != null
                ? orig.Equals(cur)
                : cur.Equals(orig);
        }
    }
}
