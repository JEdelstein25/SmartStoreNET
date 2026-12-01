using SmartStore.ComponentModel;
using SmartStore.Core.Infrastructure;
using SmartStore.Services.DataExchange.Csv;
using SmartStore.Services.DataExchange.Import;

namespace SmartStore.Admin.Infrastructure
{
    public class AdminStartupTask : IApplicationStart
    {
        public void Start()
        {
            TypeConverterFactory.RegisterConverter<CsvConfiguration>(new CsvConfigurationConverter());
            TypeConverterFactory.RegisterConverter<ColumnMapConverter>(new ColumnMapConverter());

            // The Telerik asset paths (WebAssetDefaultSettings) are gone with Telerik; the grid comes from Web.Framework.
        }

        public int Order => 100;
    }
}
