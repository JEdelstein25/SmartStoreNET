using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SmartStore.Data
{
    public class SqlServerDataProvider : IEfDataProvider
    {
        public virtual void ConfigureDbContext(DbContextOptionsBuilder builder, string connectionString)
        {
            builder
                .UseSqlServer(connectionString, o => o.CommandTimeout(ObjectContextBase.CommandTimeoutInSeconds))
                // Some navigations, e.g. Product.SampleDownload, are not virtual and therefore never lazy-loaded, as in EF6.
                .UseLazyLoadingProxies(o => o.IgnoreNonVirtualNavigations());
        }

        public virtual DbConnection CreateConnection(string connectionString)
        {
            return new SqlConnection(connectionString);
        }

        /// <summary>
        /// A value indicating whether this data provider supports stored procedures
        /// </summary>
        public bool StoredProceduresSupported => true;

        /// <summary>
        /// Gets a support database parameter object (used by stored procedures)
        /// </summary>
        /// <returns>Parameter</returns>
        public DbParameter GetParameter()
        {
            return new SqlParameter();
        }

        public string ProviderInvariantName => "Microsoft.Data.SqlClient";
    }
}
