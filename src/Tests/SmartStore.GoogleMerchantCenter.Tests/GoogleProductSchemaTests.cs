using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NUnit.Framework;
using SmartStore.Data;
using SmartStore.Data.Setup.Plugins;
using SmartStore.GoogleMerchantCenter.Data;

namespace SmartStore.GoogleMerchantCenter.Tests
{
    /// <summary>
    /// The SQL Server model of <see cref="GoogleProductObjectContext"/> against the GoogleProduct table of a 4.2 shop, as
    /// SmartStore.Data.Tests/Fixtures/legacy-columns.json records it. Needs no database.
    /// </summary>
    [TestFixture]
    public class GoogleProductSchemaTests
    {
        [Test]
        public void The_model_maps_exactly_the_4_2_GoogleProduct_table()
        {
            var options = PluginObjectContext.CreateOptions<GoogleProductObjectContext>(new SqlServerDataProvider(), "Server=localhost;Database=none");
            using var ctx = new GoogleProductObjectContext(options);
            var model = ctx.GetService<IDesignTimeModel>().Model.GetRelationalModel();

            // Product is read through a view mapping: PluginDatabase creates and drops only the tables of the model.
            Assert.That(model.Tables.Select(x => x.Name), Is.EqualTo(new[] { "GoogleProduct" }));
            Assert.That(model.Views.Select(x => x.Name), Is.EqualTo(new[] { "Product" }));

            var table = model.Tables.Single();
            var expected = FixtureLines();
            var actual = ModelLines(table);

            Assert.That(expected, Has.Count.EqualTo(23 + 1 + 3));
            Assert.That(actual, Is.EqualTo(expected),
                "Missing:\n" + string.Join("\n", expected.Except(actual)) + "\nExtra:\n" + string.Join("\n", actual.Except(expected)));
        }

        private static List<string> ModelLines(ITable table)
        {
            var lines = new List<string>();

            foreach (var column in table.Columns)
            {
                var storeType = column.StoreType;
                var type = storeType.Split('(')[0];
                var identity = column.PropertyMappings.Any(x => SqlServerPropertyExtensions.GetValueGenerationStrategy(x.Property) == SqlServerValueGenerationStrategy.IdentityColumn);
                lines.Add(ColumnLine(column.Name, type, column.IsNullable, column.MaxLength, identity, DefaultSql(column.DefaultValue)));
            }

            var pk = table.PrimaryKey;
            lines.Add($"pk|{pk.Name}|{string.Join(",", pk.Columns.Select(x => x.Name))}");

            foreach (var index in table.Indexes)
            {
                lines.Add($"index|{index.Name}|{string.Join(",", index.Columns.Select(x => x.Name))}|unique={index.IsUnique}|{index.Filter}");
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;

            static string DefaultSql(object value) => value switch
            {
                null => null,
                bool b => b ? "((1))" : "((0))",
                int i => $"(({i}))",
                DateTime => "(set)",
                _ => throw new NotSupportedException(value.GetType().Name)
            };
        }

        private static List<string> FixtureLines()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "legacy-columns.json");
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var table = json.RootElement.GetProperty("tables").GetProperty("GoogleProduct");
            var lines = new List<string>();

            foreach (var c in table.GetProperty("columns").EnumerateObject())
            {
                var v = c.Value;
                var maxLength = v.GetProperty("maxLength").ValueKind == JsonValueKind.Null ? (int?)null : v.GetProperty("maxLength").GetInt32();
                var defaultSql = v.GetProperty("default").GetString();
                if (v.GetProperty("type").GetString() == "datetime" && defaultSql != null)
                {
                    // 4.2 has the time its migration ran as the default.
                    defaultSql = "(set)";
                }

                lines.Add(ColumnLine(c.Name, v.GetProperty("type").GetString(), v.GetProperty("nullable").GetBoolean(), maxLength,
                    v.GetProperty("identity").GetBoolean(), defaultSql));
            }

            var pk = table.GetProperty("primaryKey");
            lines.Add($"pk|{pk.GetProperty("name").GetString()}|{Join(pk.GetProperty("columns"))}");

            foreach (var i in table.GetProperty("indexes").EnumerateObject())
            {
                lines.Add($"index|{i.Name}|{Join(i.Value.GetProperty("columns"))}|unique={i.Value.GetProperty("unique").GetBoolean()}|{i.Value.GetProperty("filter").GetString()}");
            }

            lines.Sort(StringComparer.Ordinal);
            return lines;

            static string Join(JsonElement array) => string.Join(",", array.EnumerateArray().Select(x => x.GetString()));
        }

        private static string ColumnLine(string column, string type, bool nullable, int? maxLength, bool identity, string defaultSql)
        {
            return $"column|{column}|{type}|null={nullable}|{maxLength}|identity={identity}|{defaultSql}";
        }
    }
}
