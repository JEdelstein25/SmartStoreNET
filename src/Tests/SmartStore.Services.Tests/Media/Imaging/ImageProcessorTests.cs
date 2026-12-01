using System;
using System.IO;
using System.Text;
using Moq;
using NUnit.Framework;
using SkiaSharp;
using SmartStore.Core.Events;
using SmartStore.Services.Media.Imaging;
using SmartStore.Services.Media.Imaging.Impl;

namespace SmartStore.Services.Tests.Media.Imaging
{
    [TestFixture]
    public class ImageProcessorTests
    {
        private IImageProcessor _processor;

        [SetUp]
        public void SetUp()
        {
            _processor = new DefaultImageProcessor(new SkiaImageFactory(), new Mock<IEventPublisher>().Object);
        }

        // Fixtures were made with ImageMagick: lion.jpg 600x397, badge.png 360x240 with transparent
        // corners, sportscar.webp 480x333.
        [TestCase("lion.jpg", 250, null, null, null, 250, 165, "jpeg")]
        [TestCase("lion.jpg", 1000, null, null, null, 600, 397, "jpeg")] // never upscales
        [TestCase("badge.png", null, 90, null, null, 90, 60, "png")]
        [TestCase("badge.png", null, null, 80, null, 120, 80, "png")]
        [TestCase("sportscar.webp", 200, null, null, null, 200, 139, "webp")]
        [TestCase("sportscar.webp", null, 120, 120, "crop", 120, 120, "webp")]
        [TestCase("sportscar.webp", null, 120, 120, "stretch", 120, 120, "webp")]
        public void Resizes_fixture(string fixture, int? size, int? width, int? height, string mode, int expectedWidth, int expectedHeight, string expectedFormat)
        {
            var query = new ProcessImageQuery(OpenFixture(fixture))
            {
                MaxSize = size,
                MaxWidth = width ?? size,
                MaxHeight = height ?? size,
                ScaleMode = mode,
                Format = Path.GetExtension(fixture).TrimStart('.')
            };

            var output = Process(query, out var result);

            Assert.That(result.Image.Size, Is.EqualTo(new System.Drawing.Size(expectedWidth, expectedHeight)));
            Assert.That(result.Image.Format.Name, Is.EqualTo(expectedFormat));
            AssertEncoded(output, expectedWidth, expectedHeight, expectedFormat);
        }

        [Test]
        public void Converts_webp_to_png()
        {
            var query = new ProcessImageQuery(OpenFixture("sportscar.webp")) { MaxSize = 100, Format = "png" };

            var output = Process(query, out var result);

            Assert.That(result.Image.Format.DefaultExtension, Is.EqualTo("png"));
            AssertEncoded(output, 100, 69, "png");
        }

        [Test]
        public void Pad_keeps_transparency_and_centers_the_image()
        {
            var query = new ProcessImageQuery(OpenFixture("badge.png")) { MaxWidth = 100, MaxHeight = 100, ScaleMode = "pad", Format = "png" };

            var output = Process(query, out _);

            using var bitmap = SKBitmap.Decode(output);
            Assert.That((bitmap.Width, bitmap.Height), Is.EqualTo((100, 100)));
            // 360x240 scales to 100x67 and is centered: rows 0-16 are padding, the middle is the badge.
            Assert.That(bitmap.GetPixel(50, 5).Alpha, Is.EqualTo(0));
            Assert.That(bitmap.GetPixel(50, 94).Alpha, Is.EqualTo(0));
            Assert.That(bitmap.GetPixel(15, 50).Alpha, Is.EqualTo(255));
        }

        [Test]
        public void Background_color_fills_transparent_pixels()
        {
            using var image = _processor.Factory.LoadImage(OpenFixture("badge.png"));
            image.Transform(x => x
                .BackgroundColor(System.Drawing.Color.FromArgb(0, 255, 0))
                .Format(_processor.Factory.GetImageFormat("jpg")));

            using var stream = new MemoryStream();
            image.Save(stream);
            var output = stream.ToArray();

            using var bitmap = SKBitmap.Decode(output);
            var corner = bitmap.GetPixel(2, 2);
            Assert.That(corner.Green, Is.GreaterThan(200));
            Assert.That(corner.Red, Is.LessThan(50));
            AssertEncoded(output, 360, 240, "jpeg");
        }

        [TestCase("jpg", true)]
        [TestCase("jpeg", true)]
        [TestCase("png", true)]
        [TestCase("webp", true)]
        [TestCase("gif", true)]
        [TestCase("tiff", false)]
        [TestCase("svg", false)]
        public void Knows_supported_formats(string extension, bool supported)
        {
            Assert.That(_processor.Factory.IsSupportedImage(extension), Is.EqualTo(supported));
        }

        private byte[] Process(ProcessImageQuery query, out ProcessImageResult result)
        {
            result = _processor.ProcessImage(query);
            using var stream = new MemoryStream();
            result.Image.Save(stream);
            return stream.ToArray();
        }

        private static Stream OpenFixture(string name)
        {
            return File.OpenRead(Path.Combine(TestContext.CurrentContext.TestDirectory, "Media", "Imaging", "Fixtures", name));
        }

        private static void AssertEncoded(byte[] data, int width, int height, string format)
        {
            switch (format)
            {
                case "jpeg":
                    Assert.That(data[0] == 0xFF && data[1] == 0xD8, "Output is not a JPEG.");
                    break;
                case "png":
                    Assert.That(Encoding.ASCII.GetString(data, 1, 3), Is.EqualTo("PNG"));
                    break;
                case "webp":
                    Assert.That(Encoding.ASCII.GetString(data, 0, 4) + Encoding.ASCII.GetString(data, 8, 4), Is.EqualTo("RIFFWEBP"));
                    break;
                default:
                    throw new ArgumentException(format);
            }

            using var codec = SKCodec.Create(new MemoryStream(data));
            Assert.That((codec.Info.Width, codec.Info.Height), Is.EqualTo((width, height)));
        }
    }
}
