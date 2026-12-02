using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Services.DataExchange.Import;

namespace SmartStore.Services.Tests.DataExchange
{
    [TestFixture]
    public class EntityImporterBaseTests
    {
        private class TestImporter : EntityImporterBase
        {
            protected override void Import(ImportExecuteContext context) => Initialize(context);
        }

        [Test]
        public void Initialize_creates_nested_download_folder()
        {
            var importFolder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            System.IO.Directory.CreateDirectory(importFolder);

            try
            {
                var context = new ImportExecuteContext(CancellationToken.None, null, null)
                {
                    ImportFolder = importFolder,
                    DataExchangeSettings = new DataExchangeSettings(),
                    DataTable = new LightweightDataTable(new List<IDataColumn>(), new List<object[]>()),
                    ColumnMap = new ColumnMap(),
                    Result = new ImportResult()
                };

                var importer = new TestImporter();
                importer.Execute(context);

                // The images go to <import folder>/Content/DownloadedImages on every OS,
                // not to a single folder whose name contains a backslash.
                var expected = Path.Combine(importFolder, "Content", "DownloadedImages");
                Assert.That(importer.ImageDownloadFolder, Is.EqualTo(expected));
                Assert.That(System.IO.Directory.Exists(expected), Is.True);
                Assert.That(System.IO.Directory.GetDirectories(importFolder), Is.EqualTo(new[] { Path.Combine(importFolder, "Content") }));
            }
            finally
            {
                System.IO.Directory.Delete(importFolder, true);
            }
        }
    }
}
