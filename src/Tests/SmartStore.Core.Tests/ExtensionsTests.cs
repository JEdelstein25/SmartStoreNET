using System.IO;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using SmartStore.Tests;

namespace SmartStore.Core.Tests
{
    [TestFixture]
    public class ExtensionsTests
    {
        private Stream GetFileStream(string fileName)
        {
            return typeof(ExtensionsTests).Assembly.GetManifestResourceStream("SmartStore.Core.Tests.Files.{0}".FormatInvariant(fileName));
        }

        [Test]
        public void Can_check_IsNullOrDefault()
        {
            int? x1 = null;
            x1.IsNullOrDefault().ShouldBeTrue();

            int? x2 = 0;
            x2.IsNullOrDefault().ShouldBeTrue();

            int? x3 = 1;
            x3.IsNullOrDefault().ShouldBeFalse();
        }

        [Test]
        public void Can_Strip_Html()
        {
            var html = GetFileStream("testdata.html").AsString();
            var text = html.RemoveHtml();

            ClassicAssert.IsTrue(text.StartsWith("Produktmerkmale"), "StartsWith Produktmerkmale");
            ClassicAssert.IsFalse(text.Contains("function()"), "No function()");
            ClassicAssert.IsFalse(text.Contains(".someclass"), "No .someclass");
            ClassicAssert.IsFalse(text.Contains("This is a comment and should be stripped from result"), "No comment");
            ClassicAssert.IsTrue(text.EndsWith("Technologie:WCDM"), "EndsWith Technologie:WCDM");
        }
    }
}



