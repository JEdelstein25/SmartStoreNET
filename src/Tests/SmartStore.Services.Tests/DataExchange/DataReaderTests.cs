using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using SmartStore.Services.DataExchange.Csv;
using SmartStore.Services.DataExchange.Excel;
using SmartStore.Services.DataExchange.Import;
using SmartStore.Tests;

namespace SmartStore.Services.Tests.DataExchange
{
    [TestFixture]
    public class DataReaderTests
    {
        private Stream GetFileStream(string fileName)
        {
            return typeof(DataReaderTests).Assembly.GetManifestResourceStream("SmartStore.Services.Tests.DataExchange.Files.{0}".FormatInvariant(fileName));
        }

        [Test]
        public void CsvReaderThrowsIfNotInitialized()
        {
            using (var csv = new CsvDataReader(new StreamReader(GetFileStream("testdata.csv"))))
            {
                ExceptionAssert.Throws<InvalidOperationException>(() => { var value = csv["Name"]; });
            }
        }

        [Test]
        public void ExcelReaderThrowsIfNotInitialized()
        {
            using (var excel = new ExcelDataReader(GetFileStream("testdata.xlsx"), true))
            {
                ExceptionAssert.Throws<InvalidOperationException>(() => { var value = excel["Name"]; });
            }
        }

        [Test]
        public void CanReadExcel()
        {
            IDataTable table;

            using (var excel = new ExcelDataReader(GetFileStream("testdata.xlsx"), true))
            {
                table = LightweightDataTable.FromDataReader(excel);
            }

            VerifyDataTable(table);
        }

        [Test]
        public void CanReadCsv()
        {
            IDataTable table;

            using (var csv = new CsvDataReader(new StreamReader(GetFileStream("testdata.csv"), Encoding.UTF8)))
            {
                table = LightweightDataTable.FromDataReader(csv);
            }

            VerifyDataTable(table);
        }

        private void VerifyDataTable(IDataTable table)
        {
            ClassicAssert.AreEqual(12, table.Columns.Count, "Columns Count");
            ClassicAssert.AreEqual(10, table.Rows.Count, "Rows Count");

            var cols = table.Columns;

            ClassicAssert.AreEqual("Id", cols[0].Name);
            ClassicAssert.AreEqual("Sku", cols[1].Name);
            ClassicAssert.AreEqual("Name", cols[2].Name);
            ClassicAssert.AreEqual("Description", cols[3].Name);
            ClassicAssert.AreEqual("Bool", cols[4].Name);
            ClassicAssert.AreEqual("Date", cols[5].Name);
            ClassicAssert.AreEqual("OADate", cols[6].Name);
            ClassicAssert.AreEqual("UnixDate", cols[7].Name);
            ClassicAssert.AreEqual("Int", cols[8].Name);
            ClassicAssert.AreEqual("Double", cols[9].Name);
            ClassicAssert.AreEqual("Guid", cols[10].Name);
            ClassicAssert.AreEqual("IntList", cols[11].Name);

            var rows = table.Rows;

            rows[3]["Sku"].ShouldEqual("SKU 4");
            rows[1]["Name"].ShouldEqual("äöü");
            rows[7]["Description"].ShouldEqual("Description 8");
            rows[0]["Bool"].Convert<bool>().ShouldBeTrue();
            rows[5]["Bool"].Convert<bool>().ShouldBeTrue();
            rows[6]["Bool"].Convert<bool>().ShouldBeFalse();
            rows[3]["Double"].Convert<double>().ShouldEqual(9999.765);
            rows[0]["OADate"].Convert<DateTime>().ShouldEqual(DateTime.FromOADate(rows[0]["OADate"].Convert<double>()));
            rows[3]["Guid"].Convert<Guid>().ShouldEqual(Guid.Parse("77866957-eec3-4b35-950f-10d1699ac46d"));

            rows[0]["IntList"].Convert<List<int>>().ShouldSequenceEqual(new List<int> { 1, 2, 3, 4 });
            rows[1]["IntList"].Convert<List<short>>().ShouldSequenceEqual(new List<short> { 1, 2, 3, 4 });
            rows[5]["IntList"].Convert<List<double>>().ShouldSequenceEqual(new List<double> { 1, 2, 3, 4 });
        }
    }

}



