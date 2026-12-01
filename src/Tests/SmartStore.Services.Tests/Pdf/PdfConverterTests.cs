using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmartStore.Services.Pdf;

namespace SmartStore.Services.Tests.Pdf
{
    [TestFixture]
    public class PdfConverterTests
    {
        // Three pages: two forced page breaks, with headings for the table of contents.
        private const string ThreePages = @"<!DOCTYPE html>
<html><head><meta charset=""utf-8"" /><title>Test</title></head><body>
<h1 style=""page-break-after: always"">Chapter 1</h1>
<h1 style=""page-break-after: always"">Chapter 2</h1>
<h1>Chapter 3</h1>
</body></html>";

        private IPdfConverter _converter;

        [SetUp]
        public void SetUp()
        {
            _converter = new WkHtmlToPdfConverter();
        }

        // Expected sizes in points (1 mm = 72 / 25.4 pt).
        [TestCase(PdfPageSize.Default, PdfPagePrientation.Default, null, null, 595, 842)]
        [TestCase(PdfPageSize.A4, PdfPagePrientation.Landscape, null, null, 842, 595)]
        [TestCase(PdfPageSize.A3, PdfPagePrientation.Portrait, null, null, 842, 1191)]
        [TestCase(PdfPageSize.Letter, PdfPagePrientation.Default, null, null, 612, 792)]
        [TestCase(PdfPageSize.Letter, PdfPagePrientation.Landscape, null, null, 792, 612)]
        [TestCase(PdfPageSize.A4, PdfPagePrientation.Default, 100f, 150f, 283, 425)]
        public void Converts_html_to_pdf_with_page_size(PdfPageSize size, PdfPagePrientation orientation, float? width, float? height, int expectedWidth, int expectedHeight)
        {
            var pdf = _converter.Convert(new PdfConvertSettings
            {
                Size = size,
                Orientation = orientation,
                PageWidth = width,
                PageHeight = height,
                Page = new PdfHtmlContent(ThreePages)
            });

            AssertPdf(pdf, 3);
            var (w, h) = GetMediaBox(pdf);
            Assert.That(w, Is.EqualTo(expectedWidth).Within(1));
            Assert.That(h, Is.EqualTo(expectedHeight).Within(1));
        }

        [Test]
        public void Adds_cover_and_table_of_contents()
        {
            var pdf = _converter.Convert(new PdfConvertSettings
            {
                Title = "Cover and TOC",
                Cover = new PdfHtmlContent("<h1>Cover</h1>"),
                TocOptions = new PdfTocOptions { Enabled = true, TocHeaderText = "Contents", DisableDottedLines = true, TocTextSizeShrink = 0.9f },
                Page = new PdfHtmlContent(ThreePages)
            });

            // Cover, table of contents, then the three pages.
            AssertPdf(pdf, 5);
            Assert.That(Encoding.Latin1.GetString(pdf), Does.Contain("Contents"), "The outline should contain the TOC caption.");
        }

        [Test]
        public void Renders_html_header_and_footer_and_options()
        {
            var settings = new PdfConvertSettings
            {
                Size = PdfPageSize.Letter,
                Grayscale = true,
                LowQuality = true,
                Margins = new PdfPageMargins { Top = 35, Bottom = 35 },
                Header = new PdfHtmlContent("<div style=\"font-size: 10pt\">Header <span class=\"page\"></span>/<span class=\"topage\"></span></div>"),
                Footer = new PdfHtmlContent("<div>Footer</div>"),
                Page = new PdfHtmlContent(ThreePages)
            };
            settings.HeaderOptions.ShowLine = true;
            settings.FooterOptions.TextRight = "[page]";
            settings.PageOptions.Zoom = 1.2f;
            settings.PageOptions.BackgroundDisabled = true;

            var pdf = _converter.Convert(settings);

            AssertPdf(pdf, 3);
        }

        [Test]
        public void Removes_temporary_header_and_footer_files()
        {
            var before = TempHtmlFiles();

            _converter.Convert(new PdfConvertSettings
            {
                Header = new PdfHtmlContent("<div>Header</div>"),
                Footer = new PdfHtmlContent("<div>Footer</div>"),
                Page = new PdfHtmlContent(ThreePages)
            });

            Assert.That(TempHtmlFiles().Except(before), Is.Empty);
        }

        [Test]
        public void Throws_when_the_page_cannot_be_loaded()
        {
            var settings = new PdfConvertSettings { Page = new UnreachableUrlContent() };

            Assert.Throws<InvalidOperationException>(() => _converter.Convert(settings));
        }

        private static void AssertPdf(byte[] pdf, int expectedPages)
        {
            Assert.That(pdf, Is.Not.Null.And.Not.Empty);
            Assert.That(Encoding.ASCII.GetString(pdf, 0, 5), Is.EqualTo("%PDF-"));
            Assert.That(Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page(?![a-zA-Z])").Count, Is.EqualTo(expectedPages));
        }

        private static string[] TempHtmlFiles()
        {
            return System.IO.Directory.GetFiles(Path.GetTempPath(), "pdfgen-*.html");
        }

        private static (double Width, double Height) GetMediaBox(byte[] pdf)
        {
            var boxes = Regex.Matches(Encoding.Latin1.GetString(pdf), @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]")
                .Select(m => (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
                .Distinct()
                .ToList();

            Assert.That(boxes, Has.Count.EqualTo(1), "All pages should have the same size.");
            return boxes[0];
        }

        private class UnreachableUrlContent : IPdfContent
        {
            public PdfContentKind Kind => PdfContentKind.Url;
            public string Process(string flag) => "http://127.0.0.1:9/missing";
            public void Apply(string flag, WkHtmlToPdfDotNet.ObjectSettings settings) { }
            public void Teardown() { }
        }
    }
}
