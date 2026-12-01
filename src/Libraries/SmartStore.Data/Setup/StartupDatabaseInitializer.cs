using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Data;

namespace SmartStore.Data.Setup
{
    /// <summary>
    /// Runs on every start of an installed shop, before anything else uses the database: checks that an existing SQL Server
    /// database is at the 4.2 schema, then adds or updates the locale resources and settings this version needs.
    /// Replaces EF6's MigrateDatabaseInitializer and MigrationsConfiguration.Seed. It never changes the schema.
    /// </summary>
    public class StartupDatabaseInitializer
    {
        /// <exception cref="LegacySchemaException">The SQL Server database is not at the 4.2 schema. Nothing was written.</exception>
        public virtual void InitializeDatabase(SmartObjectContext context)
        {
            Guard.NotNull(context, nameof(context));

            if (context.Database.IsSqlServer())
            {
                // Shops on SQL Server may have been created by SmartStoreNET 4.2 or older. PostgreSQL databases are always
                // created by this version and have no __MigrationHistory.
                LegacySchemaCheck.EnsureAtHead(context.Database.GetDbConnection(), LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId);
            }

            using (new DbContextScope(context, hooksEnabled: false))
            {
                context.MigrateLocaleResources(MigrateLocaleResources);
                context.MigrateSettings(MigrateSettings);
            }
        }

        protected virtual void MigrateLocaleResources(LocaleResourcesBuilder builder)
        {
            builder.AddOrUpdate("Admin.Configuration.Settings.GeneralCommon.DisplayRegionInLanguageSelector",
                "Display region in language selector",
                "Region in der Sprachauswahl anzeigen",
                "Whether to display region/country name in language selector (e.g. 'Deutsch (Deutschland)' instead of 'Deutsch')",
                "Zeigt den Namen der Region/des Landes in der Sprachauswahl an (z. B. 'Deutsch (Deutschland)' statt 'Deutsch')");

            builder.AddOrUpdate("Admin.Packaging.SkippedFiles",
                "The following package files were skipped because transform files (.transform, .pp, .xdt) are not supported: {0}",
                "Folgende Paketdateien wurden übersprungen, weil Transformationsdateien (.transform, .pp, .xdt) nicht unterstützt werden: {0}");
        }

        protected virtual void MigrateSettings(SettingsBuilder builder)
        {
        }
    }
}
