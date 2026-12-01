using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Data;

namespace SmartStore.Data
{
    public interface IEfDataProvider : IDataProvider
    {
        /// <summary>
        /// Configures a context for this provider: connection, command timeout and lazy-loading proxies.
        /// Replaces EF6's SmartDbConfiguration and connection factory.
        /// </summary>
        void ConfigureDbContext(DbContextOptionsBuilder builder, string connectionString);

        /// <summary>
        /// Creates an unopened connection of this provider.
        /// </summary>
        DbConnection CreateConnection(string connectionString);
    }
}
