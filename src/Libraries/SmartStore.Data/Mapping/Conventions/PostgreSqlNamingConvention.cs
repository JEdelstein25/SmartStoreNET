using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace SmartStore.Data.Mapping.Conventions
{
    /// <summary>
    /// Makes the SQL Server object names valid on PostgreSQL, where index names must be unique per schema
    /// and identifiers are cut at 63 bytes. Added after <see cref="LegacySchemaConvention"/>, for Npgsql only.
    /// <list type="number">
    ///   <item>An index keeps its SQL Server name when that name is unique in the model and fits in 63 bytes.</item>
    ///   <item>Otherwise it is named IX_{Table}_{name without IX_}.</item>
    ///   <item>A name still longer than 63 bytes is cut to 54 bytes plus _ and the first 8 hex characters of the SHA-256 of the whole name.
    ///   Primary and foreign key names get this step too.</item>
    /// </list>
    /// When the step 2 name is already an index of that table, the name gets the hash of step 3 as well.
    /// A plugin's model cannot see the core's index names, so for plugin contexts every index gets the step 2 name.
    /// </summary>
    public class PostgreSqlNamingConvention : IModelFinalizingConvention
    {
        public const int MaxIdentifierBytes = 63;

        private readonly bool _qualifyAllIndexNames;

        /// <param name="qualifyAllIndexNames">Name every index IX_{Table}_{name without IX_}, as a plugin context needs.</param>
        public PostgreSqlNamingConvention(bool qualifyAllIndexNames = false)
        {
            _qualifyAllIndexNames = qualifyAllIndexNames;
        }

        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            var entityTypes = modelBuilder.Metadata.GetEntityTypes().Where(x => x.GetTableName() != null).ToList();

            var indexes = entityTypes.SelectMany(x => x.GetDeclaredIndexes()).ToList();
            var nameCounts = indexes
                .GroupBy(SqlServerName)
                .ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal);

            var taken = new HashSet<string>(nameCounts.Where(x => x.Value == 1).Select(x => x.Key), StringComparer.Ordinal);
            foreach (var index in indexes.OrderBy(x => x.DeclaringEntityType.GetTableName(), StringComparer.Ordinal).ThenBy(SqlServerName, StringComparer.Ordinal))
            {
                var name = SqlServerName(index);
                var table = index.DeclaringEntityType.GetTableName();
                var qualify = _qualifyAllIndexNames && !name.StartsWith($"IX_{table}_", StringComparison.Ordinal);
                if (qualify || nameCounts[name] > 1 || ByteCount(name) > MaxIdentifierBytes)
                {
                    var suffix = name.StartsWith("IX_", StringComparison.Ordinal) ? name.Substring(3) : name;
                    var newName = Shorten($"IX_{table}_{suffix}");
                    if (!taken.Add(newName))
                    {
                        // The table already has an index of that name, such as Order's IX_CustomerId next to IX_Order_CustomerId:
                        // add the hash of the old name, as step 3 does.
                        newName = Shorten($"IX_{table}_{suffix}", force: true);
                        taken.Add(newName);
                    }

                    // Set on the metadata, not the builder: the builder would not override names from [Index] or the mappings.
                    index.SetDatabaseName(newName, fromDataAnnotation: true);
                }
            }

            foreach (var entityType in entityTypes)
            {
                foreach (var key in entityType.GetDeclaredKeys())
                {
                    var name = key.GetName();
                    if (name != null && ByteCount(name) > MaxIdentifierBytes)
                    {
                        key.SetName(Shorten(name), fromDataAnnotation: true);
                    }
                }

                foreach (var fk in entityType.GetDeclaredForeignKeys())
                {
                    var name = fk.GetConstraintName();
                    if (name != null && ByteCount(name) > MaxIdentifierBytes)
                    {
                        fk.SetConstraintName(Shorten(name), fromDataAnnotation: true);
                    }
                }
            }
        }

        /// <summary>
        /// Returns <paramref name="name"/> when it fits in 63 bytes (and <paramref name="force"/> is false),
        /// otherwise its first 54 bytes, _ and the first 8 hex characters of its SHA-256.
        /// </summary>
        public static string Shorten(string name, bool force = false)
        {
            if (!force && ByteCount(name) <= MaxIdentifierBytes)
            {
                return name;
            }

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name))).Substring(0, 8).ToLowerInvariant();

            var cut = new StringBuilder();
            foreach (var rune in name.EnumerateRunes())
            {
                if (ByteCount(cut.ToString()) + rune.Utf8SequenceLength > 54)
                {
                    break;
                }
                cut.Append(rune.ToString());
            }

            return cut + "_" + hash;
        }

        /// <summary>
        /// The name the index has on SQL Server. Npgsql's SharedTableConvention runs first and numbers repeated names
        /// (IX_Deleted1, IX_Deleted2, ...) in the database name annotation; the index's own name keeps the original.
        /// </summary>
        private static string SqlServerName(IConventionIndex index) => index.Name ?? index.GetDatabaseName();

        private static int ByteCount(string value) => Encoding.UTF8.GetByteCount(value);
    }
}
