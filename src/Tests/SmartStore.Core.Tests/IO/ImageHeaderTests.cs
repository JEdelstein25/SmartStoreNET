using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using SmartStore.Core.IO;

namespace SmartStore.Core.Tests.IO
{
    [TestFixture]
    public class ImageHeaderTests
    {
        // 7x5 bilevel TIFF. The fast parsers don't know TIFF.
        const string Tiff7x5 = "SUkqAE4AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADQAAAQMAAQAAAAcAAAABAQMAAQAAAAUAAAACAQMAAQAAABAAAAADAQMAAQAAAAEAAAAGAQMAAQAAAAEAAAAKAQMAAQAAAAEAAAARAQQAAQAAAAgAAAASAQMAAQAAAAEAAAAVAQMAAQAAAAEAAAAWAQMAAQAAAAUAAAAXAQQAAQAAAEYAAAAcAQMAAQAAAAEAAAApAQMAAgAAAAAAAQAAAAAA";

        // 16x12 icon. The fast parsers don't know ICO.
        const string Ico16x12 = "AAABAAEAEAwCAAEAAQCQAAAAFgAAACgAAAAQAAAAGAAAAAEAAQAAAAAAMAAAAAAAAAAAAAAAAgAAAAIAAAD/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==";

        // 13x6 JPEG with an FF 00 fill byte after the APP0 segment, which the fast JPEG parser misreads as a segment and fails on.
        const string Jpeg13x6FillAfterApp0 = "/9j/4AAQSkZJRgABAQAAAQABAAD/AP/bAEMAAwICAwICAwMDAwQDAwQFCAUFBAQFCgcHBggMCgwMCwoLCw0OEhANDhEOCwsQFhARExQVFRUMDxcYFhQYEhQVFP/AAAsIAAYADQEBEQD/xAAVAAEBAAAAAAAAAAAAAAAAAAAACf/EABQQAQAAAAAAAAAAAAAAAAAAAAD/2gAIAQEAAD8AqmP/2Q==";

        const string Png9x4 = "iVBORw0KGgoAAAANSUhEUgAAAAkAAAAEAQMAAABmwYeNAAAAA1BMVEUAgACc+aWRAAAAC0lEQVQI12NgQAAAAAwAAeQ06mYAAAAASUVORK5CYII=";

        const string Gif11x3 = "R0lGODlhCwADAPAAAP//AAAAACH5BAAAAAAALAAAAAALAAMAAAIFhI+pmwUAOw==";

        [TestCase(Tiff7x5, 7, 5)]
        [TestCase(Ico16x12, 16, 12)]
        [TestCase(Jpeg13x6FillAfterApp0, 13, 6)]
        [TestCase(Png9x4, 9, 4)]
        [TestCase(Gif11x3, 11, 3)]
        public void GetDimensions_reads_width_and_height_and_rewinds(string base64, int width, int height)
        {
            using (var stream = new MemoryStream(Convert.FromBase64String(base64)))
            {
                var size = ImageHeader.GetDimensions(stream, true);

                Assert.That(size.Width, Is.EqualTo(width));
                Assert.That(size.Height, Is.EqualTo(height));
                Assert.That(stream.Position, Is.EqualTo(0));
            }
        }

        [Test]
        public void GetDimensions_throws_when_no_reader_finds_a_size()
        {
            var buffer = Encoding.ASCII.GetBytes("this is not an image");

            Assert.Catch<ArgumentException>(() => ImageHeader.GetDimensions(buffer));
        }
    }
}
