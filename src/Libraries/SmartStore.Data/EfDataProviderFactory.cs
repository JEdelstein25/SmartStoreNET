using SmartStore.Core.Data;

namespace SmartStore.Data
{
    public partial class EfDataProviderFactory : DataProviderFactory
    {
        public EfDataProviderFactory()
            : this(DataSettings.Current)
        {
        }

        public EfDataProviderFactory(DataSettings settings)
            : base(settings)
        {
        }

        public override IDataProvider LoadDataProvider()
        {
            var providerName = Settings.DataProvider;
            if (providerName.IsEmpty())
            {
                throw new SmartException("Data Settings doesn't contain a providerName");
            }

            switch (providerName.ToLowerInvariant())
            {
                case "sqlserver":
                    return new SqlServerDataProvider();
                case "postgresql":
                    return new PostgreSqlDataProvider();
                case "sqlce":
                    throw new SmartException("SQL Server Compact is no longer supported. Move the shop's database to SQL Server or PostgreSQL and set DataProvider in Settings.txt to 'sqlserver' or 'postgresql'.");
                default:
                    throw new SmartException(string.Format("Unsupported dataprovider name: {0}", providerName));
            }
        }

    }
}
