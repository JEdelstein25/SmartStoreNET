using Microsoft.EntityFrameworkCore;

namespace SmartStore.Data.Setup.Plugins
{
    /// <summary>
    /// Base of a plugin's own EF Core context, such as the Tax plugin's TaxRateObjectContext. The model holds only the plugin's
    /// entities: map them in <see cref="ObjectContextBase.OnModelCreating"/> and call the base method last. The conventions,
    /// save hooks and provider configuration are those of <see cref="SmartObjectContext"/>, so the context gets the shop's
    /// connection and provider through <see cref="CreateOptions{TContext}"/>.
    /// <see cref="PluginDatabase"/> creates and drops the plugin's tables and checks them at startup.
    /// </summary>
    /// <remarks>
    /// SmartStoreNET 4.2 created plugin tables with EF6 migrations, recorded in __MigrationHistory under the plugin's ContextKey.
    /// <see cref="ContextKey"/> and <see cref="HeadMigrationId"/> name that history, so an old shop's plugin tables are recognized.
    /// </remarks>
    public abstract class PluginObjectContext : ObjectContextBase
    {
        protected PluginObjectContext(DbContextOptions options)
            : base(options)
        {
        }

        /// <summary>
        /// The plugin's model cannot see the core's index names, which PostgreSQL requires to be unique per schema.
        /// </summary>
        protected sealed override bool QualifyAllPostgreSqlIndexNames => true;

        /// <summary>
        /// The ContextKey of the plugin's EF6 migrations configuration in 4.2, such as "SmartStore.TaxCountryStateZip". Never change it.
        /// </summary>
        public abstract string ContextKey { get; }

        /// <summary>
        /// The last EF6 migration of the plugin in 4.2, such as "201403112350417_Initial": the schema the model maps.
        /// </summary>
        public abstract string HeadMigrationId { get; }

        /// <summary>
        /// Options for a plugin context on the shop's database, configured by the same <paramref name="dataProvider"/> as the core context.
        /// </summary>
        public static DbContextOptions<TContext> CreateOptions<TContext>(IEfDataProvider dataProvider, string connectionString)
            where TContext : PluginObjectContext
        {
            Guard.NotNull(dataProvider, nameof(dataProvider));

            var builder = new DbContextOptionsBuilder<TContext>();
            dataProvider.ConfigureDbContext(builder, connectionString);
            return builder.Options;
        }
    }
}
