using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;

namespace SmartStore.Data.Tests
{
    /// <summary>
    /// Builds SmartObjectContext's model without a database and checks it against the schema of a real 4.2 shop
    /// (Fixtures/legacy-columns.json, see Fixtures/README.md).
    /// </summary>
    [TestFixture]
    public class SchemaTests
    {
        // The plugins' tables (#121) and EF6's migration history are not part of SmartObjectContext.
        private static readonly HashSet<string> _notInCoreModel = new(StringComparer.Ordinal)
        {
            "__MigrationHistory", "GoogleProduct", "ShippingByTotal", "ShippingByWeight", "TaxRate"
        };

        // CustomerContent and its six subtypes are mapped table-per-type. EF Core gives a key one name in every table of the
        // hierarchy and indexes a subtype's key column in the base table too, so it cannot reproduce EF6's per-table
        // PK_dbo.{Table} names nor the IX_Id index of each subtype table. Constraint and index names do not matter when
        // the context reads and writes an existing database; fresh installs create these names in InstallDatabaseInitializer.CreateTables.
        private static readonly HashSet<string> _tptLimitations = new(StringComparer.Ordinal)
        {
            "CustomerContent.PK: expected PK_dbo.CustomerContent(Id), model has PK_CustomerContent(Id)",
            "BlogComment.PK: expected PK_dbo.BlogComment(Id), model has PK_BlogComment(Id)",
            "ForumPostVote.PK: expected PK_dbo.ForumPostVote(Id), model has PK_ForumPostVote(Id)",
            "NewsComment.PK: expected PK_dbo.NewsComment(Id), model has PK_NewsComment(Id)",
            "PollVotingRecord.PK: expected PK_dbo.PollVotingRecord(Id), model has PK_PollVotingRecord(Id)",
            "ProductReview.PK: expected PK_dbo.ProductReview(Id), model has PK_ProductReview(Id)",
            "ProductReviewHelpfulness.PK: expected PK_dbo.ProductReviewHelpfulness(Id), model has PK_ProductReviewHelpfulness(Id)",
            "BlogComment: index IX_Id missing from the model",
            "ForumPostVote: index IX_Id missing from the model",
            "NewsComment: index IX_Id missing from the model",
            "PollVotingRecord: index IX_Id missing from the model",
            "ProductReview: index IX_Id missing from the model",
            "ProductReviewHelpfulness: index IX_Id missing from the model",
        };

        [Test]
        public void SqlServer_model_matches_legacy_schema()
        {
            var model = BuildModel(o => o.UseSqlServer("Server=localhost;Database=SmartStore"));
            using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "legacy-columns.json")));

            var differences = new List<string>();
            var expectedTables = fixture.RootElement.GetProperty("tables").EnumerateObject()
                .Where(x => !_notInCoreModel.Contains(x.Name))
                .ToDictionary(x => x.Name, x => x.Value, StringComparer.Ordinal);
            var actualTables = model.GetRelationalModel().Tables.ToDictionary(x => x.Name, StringComparer.Ordinal);

            foreach (var name in expectedTables.Keys.Except(actualTables.Keys))
                differences.Add($"{name}: table missing from the model");
            foreach (var name in actualTables.Keys.Except(expectedTables.Keys))
                differences.Add($"{name}: table not in the legacy schema");

            foreach (var (name, expected) in expectedTables)
            {
                if (actualTables.TryGetValue(name, out var actual))
                    CompareTable(name, expected, actual, differences);
            }

            // Each known limitation must still occur, so the list cannot hide a regression or go stale.
            Assert.That(_tptLimitations.Except(differences), Is.Empty, "Known TPT differences that no longer occur; remove them from the list");
            differences.RemoveAll(_tptLimitations.Contains);

            Assert.That(differences, Is.Empty, $"{differences.Count} difference(s):\n" + string.Join("\n", differences));
        }

        [Test]
        public void PostgreSql_model_has_unique_index_names_that_fit_63_bytes()
        {
            var sqlServer = BuildModel(o => o.UseSqlServer("Server=localhost;Database=SmartStore")).GetRelationalModel();
            var postgres = BuildModel(o => o.UseNpgsql("Host=localhost;Database=smartstore")).GetRelationalModel();

            var identifiers = postgres.Tables.SelectMany(t =>
                new[] { t.Name, t.PrimaryKey?.Name }
                    .Concat(t.Columns.Select(c => c.Name))
                    .Concat(t.Indexes.Select(i => i.Name))
                    .Concat(t.ForeignKeyConstraints.Select(f => f.Name))
                    .Concat(t.UniqueConstraints.Select(u => u.Name)))
                .Where(x => x != null)
                .ToList();
            Assert.That(identifiers.Where(x => Encoding.UTF8.GetByteCount(x) > 63), Is.Empty);

            var indexNames = postgres.Tables.SelectMany(t => t.Indexes).Select(i => i.Name).ToList();
            Assert.That(indexNames.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key), Is.Empty);

            // SQL Server names that are unique and short enough stay; repeated ones get the table name.
            var sqlIndexes = sqlServer.Tables.SelectMany(t => t.Indexes.Select(i => (Table: t.Name, Columns: Columns(i), i.Name))).ToList();
            var pgIndexes = postgres.Tables.SelectMany(t => t.Indexes.Select(i => (Table: t.Name, Columns: Columns(i), i.Name))).ToList();
            var sqlNameCounts = sqlIndexes.GroupBy(x => x.Name).ToDictionary(g => g.Key, g => g.Count());
            Assert.That(pgIndexes.Select(x => (x.Table, x.Columns)), Is.EquivalentTo(sqlIndexes.Select(x => (x.Table, x.Columns))));
            foreach (var sql in sqlIndexes.Where(x => sqlNameCounts[x.Name] == 1 && x.Name.Length <= 63))
            {
                Assert.That(pgIndexes.Count(x => x.Table == sql.Table && x.Name == sql.Name && x.Columns == sql.Columns), Is.EqualTo(1), sql.Name);
            }

            Assert.That(pgIndexes.Count(x => x.Table == "Order" && x.Name == "IX_Order_Deleted"), Is.EqualTo(1));
            Assert.That(sqlIndexes.Count(x => x.Table == "Order" && x.Name == "IX_Deleted"), Is.EqualTo(1));
        }

        private static IModel BuildModel(Action<DbContextOptionsBuilder<SmartObjectContext>> configure)
        {
            var options = new DbContextOptionsBuilder<SmartObjectContext>();
            configure(options);
            using var context = new SmartObjectContext(options.Options);
            return context.GetService<IDesignTimeModel>().Model;
        }

        private static string Columns(ITableIndex index) => string.Join(",", index.Columns.Select(c => c.Name));

        private static void CompareTable(string table, JsonElement expected, ITable actual, List<string> differences)
        {
            void Check(string what, object expectedValue, object actualValue)
            {
                if (!Equals(expectedValue, actualValue))
                    differences.Add($"{table}.{what}: expected {expectedValue ?? "null"}, model has {actualValue ?? "null"}");
            }

            static string List(JsonElement array) => string.Join(",", array.EnumerateArray().Select(x => x.GetString()));

            // Columns
            var expectedColumns = expected.GetProperty("columns").EnumerateObject().ToDictionary(x => x.Name, x => x.Value);
            var actualColumns = actual.Columns.ToDictionary(x => x.Name);
            foreach (var name in expectedColumns.Keys.Except(actualColumns.Keys))
                differences.Add($"{table}.{name}: column missing from the model");
            foreach (var name in actualColumns.Keys.Except(expectedColumns.Keys))
                differences.Add($"{table}.{name}: column not in the legacy schema");

            foreach (var (name, column) in expectedColumns)
            {
                if (!actualColumns.TryGetValue(name, out var actualColumn))
                    continue;

                Check(name, StoreType(column), actualColumn.StoreType);
                Check(name + " nullable", column.GetProperty("nullable").GetBoolean(), actualColumn.IsNullable);
                Check(name + " identity", column.GetProperty("identity").GetBoolean(), IsIdentity(actualColumn));
                Check(name + " default", NormalizeDefault(column.GetProperty("default")), ModelDefault(actualColumn));
            }

            // Primary key
            var pk = expected.GetProperty("primaryKey");
            Check("PK", $"{pk.GetProperty("name").GetString()}({List(pk.GetProperty("columns"))})",
                actual.PrimaryKey == null ? null : $"{actual.PrimaryKey.Name}({string.Join(",", actual.PrimaryKey.Columns.Select(c => c.Name))})");

            // Foreign keys
            var expectedFks = expected.GetProperty("foreignKeys").EnumerateObject().ToDictionary(x => x.Name, x => x.Value);
            var actualFks = actual.ForeignKeyConstraints.ToDictionary(x => x.Name);
            foreach (var name in expectedFks.Keys.Except(actualFks.Keys))
                differences.Add($"{table}: FK {name} missing from the model");
            foreach (var name in actualFks.Keys.Except(expectedFks.Keys))
                differences.Add($"{table}: FK {name} not in the legacy schema");
            foreach (var (name, fk) in expectedFks)
            {
                if (!actualFks.TryGetValue(name, out var actualFk))
                    continue;

                Check(name,
                    $"({List(fk.GetProperty("columns"))}) -> {fk.GetProperty("referencedTable").GetString()}({List(fk.GetProperty("referencedColumns"))}) ON DELETE {fk.GetProperty("onDelete").GetString()}",
                    $"({string.Join(",", actualFk.Columns.Select(c => c.Name))}) -> {actualFk.PrincipalTable.Name}({string.Join(",", actualFk.PrincipalColumns.Select(c => c.Name))}) ON DELETE {OnDelete(actualFk.OnDeleteAction)}");
            }

            // Indexes
            var expectedIndexes = expected.GetProperty("indexes").EnumerateObject().ToDictionary(x => x.Name, x => x.Value);
            var actualIndexes = actual.Indexes.ToDictionary(x => x.Name);
            foreach (var name in expectedIndexes.Keys.Except(actualIndexes.Keys))
                differences.Add($"{table}: index {name} missing from the model");
            foreach (var name in actualIndexes.Keys.Except(expectedIndexes.Keys))
                differences.Add($"{table}: index {name} not in the legacy schema");
            foreach (var (name, index) in expectedIndexes)
            {
                if (!actualIndexes.TryGetValue(name, out var actualIndex))
                    continue;

                var include = index.GetProperty("include").EnumerateArray().Select(x => x.GetString()).OrderBy(x => x);
                var filter = index.GetProperty("filter");
                Check(name,
                    $"({List(index.GetProperty("columns"))}) unique={index.GetProperty("unique").GetBoolean()} include=({string.Join(",", include)}) filter={(filter.ValueKind == JsonValueKind.Null ? null : filter.GetString())}",
                    $"({Columns(actualIndex)}) unique={actualIndex.IsUnique} include=({string.Join(",", IncludeColumns(actualIndex).OrderBy(x => x))}) filter={actualIndex.Filter}");
            }
        }

        private static string StoreType(JsonElement column)
        {
            var type = column.GetProperty("type").GetString();
            return type switch
            {
                "nvarchar" or "varchar" or "varbinary" or "nchar" or "char" or "binary" =>
                    $"{type}({(column.GetProperty("maxLength").GetInt32() is var length && length == -1 ? "max" : length.ToString(CultureInfo.InvariantCulture))})",
                "decimal" => $"decimal({column.GetProperty("precision").GetInt32()},{column.GetProperty("scale").GetInt32()})",
                _ => type
            };
        }

        private static bool IsIdentity(IColumn column)
            => column.PropertyMappings.Any(m =>
                SqlServerPropertyExtensions.GetValueGenerationStrategy(m.Property, StoreObjectIdentifier.Table(column.Table.Name, column.Table.Schema)) == SqlServerValueGenerationStrategy.IdentityColumn);

        private static IEnumerable<string> IncludeColumns(ITableIndex index)
        {
            var properties = SqlServerIndexExtensions.GetIncludeProperties(index.MappedIndexes.First()) ?? Array.Empty<string>();
            var entityType = index.MappedIndexes.First().DeclaringEntityType;
            return properties.Select(p => entityType.FindProperty(p).GetColumnName());
        }

        private static string OnDelete(ReferentialAction action) => action switch
        {
            ReferentialAction.Cascade => "CASCADE",
            ReferentialAction.NoAction or ReferentialAction.Restrict => "NO_ACTION",
            ReferentialAction.SetNull => "SET_NULL",
            ReferentialAction.SetDefault => "SET_DEFAULT",
            _ => action.ToString()
        };

        /// <summary>
        /// SQL Server stores defaults as ((0)) or ('text'); compare the value inside.
        /// </summary>
        private static string NormalizeDefault(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null)
                return null;

            var text = value.GetString();
            while (text.Length >= 2 && text[0] == '(' && text[^1] == ')')
                text = text[1..^1];
            if (text.Length >= 2 && text[0] == '\'' && text[^1] == '\'')
                text = text[1..^1].Replace("''", "'");

            return text;
        }

        private static string ModelDefault(IColumn column)
        {
            if (column.DefaultValueSql != null)
                return column.DefaultValueSql;

            return column.DefaultValue switch
            {
                null => null,
                bool b => b ? "1" : "0",
                DateTime d => d.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture),
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                var other => other.ToString()
            };
        }
    }
}
