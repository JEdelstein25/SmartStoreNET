using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Configuration;
using SmartStore.Core.Domain.Directory;
using SmartStore.Core.Domain.Localization;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Stores;
using SmartStore.Data.Setup;
using SmartStore.Data.Tests.Legacy;

namespace SmartStore.Data.Tests.Setup
{
    [TestFixture]
    public class InstallDatabaseTests
    {
        private const string StartupResourceKey = "Admin.Configuration.Settings.GeneralCommon.DisplayRegionInLanguageSelector";

        [Test]
        public void Fresh_install_seeds_a_shop_that_loads_through_the_context_and_starts()
        {
            using var db = TestDatabase.Create(createSchema: false);

            using (var ctx = db.CreateContext())
            {
                new InstallDatabaseInitializer { DataSeeders = new[] { new TestSeeder() } }.InitializeDatabase(ctx);
            }

            using (var ctx = db.CreateContext())
            {
                var language = ctx.Set<Language>().Single();
                Assert.That(language.LanguageCulture, Is.EqualTo("en-US"));

                var currencies = ctx.Set<Currency>().OrderBy(x => x.DisplayOrder).ToList();
                Assert.That(currencies.Select(x => x.CurrencyCode), Is.EqualTo(new[] { "USD", "GBP", "AUD", "CAD", "EUR", "CHF", "CNY", "HKD", "JPY", "RUB", "TRY", "SEK" }));

                var store = ctx.Set<Store>().Single();
                Assert.That(store.Name, Is.EqualTo("Your store name"));
                Assert.That(store.PrimaryStoreCurrency.CurrencyCode, Is.EqualTo("EUR"));

                var setting = ctx.Set<Setting>().Single(x => x.Name == "CommonSettings.UseStoredProceduresIfSupported");
                Assert.That(setting.Value, Is.EqualTo("True"));
                Assert.That(ctx.Set<Setting>().Count(), Is.GreaterThan(300));

                if (ctx.Database.IsSqlServer())
                {
                    Assert.That(ReadHead(db.ConnectionString), Is.EqualTo(LegacySchemaCheck.CoreHeadMigrationId));
                    Assert.That(ctx.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.procedures WHERE name = 'ProductTagCountLoadAll'").Single(), Is.EqualTo(1));
                }
                else
                {
                    // PostgreSQL gets no EF6 history, and the case-insensitive collation from the model.
                    Assert.That(ctx.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables WHERE table_name = '__MigrationHistory'").Single(), Is.EqualTo(0));
                    Assert.That(ctx.Database.SqlQueryRaw<int>($"SELECT COUNT(*)::int AS \"Value\" FROM pg_collation WHERE collname = '{ObjectContextBase.PostgreSqlCaseInsensitiveCollation}'").Single(), Is.EqualTo(1));
                    Assert.That(ctx.Set<Setting>().Count(x => x.Name == "commonsettings.usestoredproceduresifsupported"), Is.EqualTo(1));
                }

                Assert.That(ctx.Set<LocaleStringResource>().Count(x => x.ResourceName == StartupResourceKey), Is.EqualTo(0));
            }

            // The first start accepts the new database and adds this version's resources.
            using (var ctx = db.CreateContext())
            {
                new StartupDatabaseInitializer().InitializeDatabase(ctx);
            }

            using (var ctx = db.CreateContext())
            {
                Assert.That(ctx.Set<LocaleStringResource>().Single(x => x.ResourceName == StartupResourceKey).ResourceValue, Is.EqualTo("Display region in language selector"));
            }
        }

        [Test]
        public void PostgreSql_create_script_creates_the_collation_before_the_tables()
        {
            var options = new DbContextOptionsBuilder<SmartObjectContext>();
            new PostgreSqlDataProvider().ConfigureDbContext(options, "Host=localhost;Database=smartstore");
            using var ctx = new SmartObjectContext(options.Options);

            var script = ctx.Database.GenerateCreateScript();
            var collation = script.IndexOf("CREATE COLLATION", StringComparison.Ordinal);

            Assert.That(collation, Is.GreaterThanOrEqualTo(0));
            Assert.That(collation, Is.LessThan(script.IndexOf("CREATE TABLE", StringComparison.Ordinal)));
        }

        [Test]
        public void Fresh_sql_server_install_has_the_schema_of_a_4_2_shop()
        {
            if (TestDatabase.ProviderName != "sqlserver")
            {
                Assert.Ignore("Only SQL Server shops have a 4.2 schema to match; runs with SMARTSTORE_TEST_DB=sqlserver.");
            }

            List<string> expected;
            using (var legacy = LegacyDatabase.CreateFromFixture())
            {
                // The plugins' tables are not part of SmartObjectContext (#121).
                legacy.Execute("DROP TABLE GoogleProduct, ShippingByTotal, ShippingByWeight, TaxRate");
                expected = Normalize(legacy.SchemaSnapshot());
            }

            using var db = TestDatabase.Create(createSchema: false);
            using (var ctx = db.CreateContext())
            {
                new InstallDatabaseInitializer().InitializeDatabase(ctx);
            }

            using var installed = LegacyDatabase.OpenExisting(new SqlConnectionStringBuilder(db.ConnectionString).InitialCatalog);
            var actual = Normalize(installed.SchemaSnapshot());

            var missing = expected.Except(actual).ToList();
            var extra = actual.Except(expected).ToList();
            Assert.That(missing.Concat(extra), Is.Empty,
                "Missing from the install:\n" + string.Join("\n", missing) + "\nNot in the 4.2 schema:\n" + string.Join("\n", extra));
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void Startup_refuses_an_older_sql_server_database_before_writing_anything()
        {
            using var legacy = LegacyDatabase.CreateFromFixture();

            // A 4.1.1 shop with a language, so the startup resources would be written if the check let it through.
            legacy.Execute($"DELETE FROM __MigrationHistory WHERE ContextKey = '{LegacySchemaCheck.CoreContextKey}' AND MigrationId = '{LegacySchemaCheck.CoreHeadMigrationId}'");
            legacy.Execute("INSERT INTO Language (Name, LanguageCulture, UniqueSeoCode, Rtl, Published, DisplayOrder, LimitedToStores) VALUES (N'English', N'en-US', N'en', 0, 1, 1, 0)");

            using (var ctx = legacy.CreateContext())
            {
                var ex = Assert.Throws<LegacySchemaException>(() => new StartupDatabaseInitializer().InitializeDatabase(ctx));
                Assert.That(ex.ActualHead, Is.EqualTo("202101251149352_V411Resources"));
            }

            Assert.That(legacy.Scalar("SELECT COUNT(*) FROM LocaleStringResource"), Is.EqualTo(0));
            Assert.That(legacy.Scalar("SELECT COUNT(*) FROM Setting"), Is.EqualTo(0));

            // The same database at the 4.2 head starts and gets the resources.
            legacy.Execute($"INSERT INTO __MigrationHistory (MigrationId, ContextKey, Model, ProductVersion) VALUES ('{LegacySchemaCheck.CoreHeadMigrationId}', '{LegacySchemaCheck.CoreContextKey}', 0x, '6.4.4')");
            using (var ctx = legacy.CreateContext())
            {
                new StartupDatabaseInitializer().InitializeDatabase(ctx);
            }

            Assert.That(legacy.Scalar($"SELECT COUNT(*) FROM LocaleStringResource WHERE ResourceName = '{StartupResourceKey}'"), Is.EqualTo(1));
        }

        private static string ReadHead(string connectionString)
        {
            using var connection = new SqlConnection(connectionString);
            return LegacySchemaCheck.ReadHead(connection, LegacySchemaCheck.CoreContextKey);
        }

        /// <summary>
        /// Drops what differs between any two databases with the same schema: the DDL dates, and the names SQL Server
        /// generates for unnamed default constraints (their definitions stay in the column lines).
        /// </summary>
        private static List<string> Normalize(List<string> snapshot)
        {
            return snapshot
                .Select(x => x.StartsWith("object|", StringComparison.Ordinal) ? x[..x.LastIndexOf('|')] : x)
                .Select(x => Regex.Replace(x, @"^object\|dbo\.DF__[^|]+\|D $", "object|dbo.DF__*|D "))
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Stands in for the web installer's seeder: the store, language, currencies and settings from the install seed data.
        /// </summary>
        private sealed class TestSeeder : IDataSeeder<SmartObjectContext>
        {
            public bool RollbackOnFailure => false;

            public void Seed(SmartObjectContext context)
            {
                var data = new TestSeedData();
                data.Initialize(context);

                var now = DateTime.UtcNow;
                var currencies = data.Currencies();
                foreach (var currency in currencies)
                {
                    // The app's auditing save hook sets these; the installer runs without the app's services here.
                    currency.CreatedOnUtc = currency.UpdatedOnUtc = now;
                }

                context.Set<Language>().Add(new Language { Name = "English", LanguageCulture = "en-US", UniqueSeoCode = "en", Published = true, DisplayOrder = 1 });
                context.Set<Currency>().AddRange(currencies);
                context.Set<MeasureDimension>().AddRange(data.MeasureDimensions());
                context.Set<MeasureWeight>().AddRange(data.MeasureWeights());
                // InvariantSeedData.Pictures() reads the sample images of the web app; the store only needs the logo's record.
                context.Set<MediaFile>().Add(new MediaFile { Name = "company-logo.png", MediaType = "image", MimeType = "image/png", Extension = "png", CreatedOnUtc = now, UpdatedOnUtc = now });
                context.SaveChanges();

                context.Set<Store>().AddRange(data.Stores());

                // What the installer's SettingService writes: one row per simple property, named {Class}.{Property}.
                foreach (var settings in data.Settings())
                {
                    foreach (var property in settings.GetType().GetProperties().Where(p => p.CanRead && p.CanWrite && IsSimple(p.PropertyType)))
                    {
                        var value = property.GetValue(settings);
                        if (value != null)
                        {
                            context.Set<Setting>().Add(new Setting { Name = settings.GetType().Name + "." + property.Name, Value = Convert.ToString(value, CultureInfo.InvariantCulture), StoreId = 0 });
                        }
                    }
                }

                context.SaveChanges();
            }

            private static bool IsSimple(Type type)
            {
                type = Nullable.GetUnderlyingType(type) ?? type;
                return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(DateTime) || type == typeof(Guid);
            }
        }

        private sealed class TestSeedData : InvariantSeedData
        {
        }
    }
}
