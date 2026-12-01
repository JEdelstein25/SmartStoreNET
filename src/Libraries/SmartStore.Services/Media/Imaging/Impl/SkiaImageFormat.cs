using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace SmartStore.Services.Media.Imaging.Impl
{
    internal sealed class SkiaImageFormat : IImageFormat
    {
        public static readonly SkiaImageFormat Jpeg = new SkiaImageFormat(SKEncodedImageFormat.Jpeg, "jpeg", "jpg", new[] { "jpg", "jpeg", "jpe", "jfif" }, "image/jpeg", true, 90);
        public static readonly SkiaImageFormat Png = new SkiaImageFormat(SKEncodedImageFormat.Png, "png", "png", new[] { "png" }, "image/png", true, 100);
        public static readonly SkiaImageFormat Webp = new SkiaImageFormat(SKEncodedImageFormat.Webp, "webp", "webp", new[] { "webp" }, "image/webp", true, 100);
        // Skia decodes GIF and BMP but cannot encode them: images in these formats are saved as PNG.
        public static readonly SkiaImageFormat Gif = new SkiaImageFormat(SKEncodedImageFormat.Gif, "gif", "gif", new[] { "gif" }, "image/gif", false, 100);
        public static readonly SkiaImageFormat Bmp = new SkiaImageFormat(SKEncodedImageFormat.Bmp, "bmp", "bmp", new[] { "bmp" }, "image/bmp", false, 100);

        public static readonly IReadOnlyList<SkiaImageFormat> All = new[] { Jpeg, Png, Webp, Gif, Bmp };

        private SkiaImageFormat(SKEncodedImageFormat format, string name, string defaultExtension, string[] extensions, string mimeType, bool canEncode, int defaultQuality)
        {
            EncodedFormat = format;
            Name = name;
            DefaultExtension = defaultExtension;
            FileExtensions = extensions;
            DefaultMimeType = mimeType;
            CanEncode = canEncode;
            DefaultQuality = defaultQuality;
        }

        public SKEncodedImageFormat EncodedFormat { get; }
        public bool CanEncode { get; }
        public int DefaultQuality { get; }

        /// <summary>
        /// The format an image in this format is saved as.
        /// </summary>
        public SkiaImageFormat OutputFormat => CanEncode ? this : Png;

        public string Name { get; }
        public string DefaultExtension { get; }
        public string DefaultMimeType { get; }
        public IEnumerable<string> FileExtensions { get; }
        public IEnumerable<string> MimeTypes => new[] { DefaultMimeType };

        public static SkiaImageFormat FromExtension(string extension)
        {
            if (extension.IsEmpty())
            {
                return null;
            }

            if (extension[0] == '.' && extension.Length > 1)
            {
                extension = extension.Substring(1);
            }

            return All.FirstOrDefault(x => x.FileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
        }

        public static SkiaImageFormat FromEncodedFormat(SKEncodedImageFormat format)
        {
            return All.FirstOrDefault(x => x.EncodedFormat == format);
        }
    }
}
