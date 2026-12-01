using System;
using System.Drawing;
using System.IO;
using SkiaSharp;

namespace SmartStore.Services.Media.Imaging.Impl
{
    public class SkiaImage : DisposableObject, IProcessableImage
    {
        private SkiaImageFormat _format;

        internal SkiaImage(SKBitmap bitmap, SkiaImageFormat format)
        {
            Bitmap = bitmap;
            _format = format;
            SourceSize = new Size(bitmap.Width, bitmap.Height);
        }

        /// <summary>
        /// The decoded pixels. Transforms replace this bitmap.
        /// </summary>
        internal SKBitmap Bitmap { get; set; }

        /// <summary>
        /// The encoder quality (1-100) for JPEG and WebP output, or <c>null</c> for the format's default.
        /// </summary>
        internal int? Quality { get; set; }

        #region IImageInfo

        /// <inheritdoc/>
        public Size Size => new Size(Bitmap.Width, Bitmap.Height);

        /// <inheritdoc/>
        public BitDepth BitDepth { get; internal set; } = BitDepth.Bit32;

        /// <inheritdoc/>
        public IImageFormat Format
        {
            get => _format.OutputFormat;
            internal set => _format = (value as SkiaImageFormat)
                ?? throw new ArgumentException($"Passed format must be '{typeof(SkiaImageFormat)}'.", nameof(value));
        }

        #endregion

        /// <inheritdoc/>
        public Size SourceSize { get; }

        /// <inheritdoc/>
        public IImage Transform(Action<IImageTransformer> transformer)
        {
            transformer(new SkiaImageTransformer(this));
            return this;
        }

        /// <inheritdoc/>
        public IImage Save(Stream stream)
        {
            Guard.NotNull(stream, nameof(stream));

            var format = _format.OutputFormat;
            var bitmap = Bitmap;
            SKBitmap flattened = null;

            if (format == SkiaImageFormat.Jpeg && bitmap.AlphaType != SKAlphaType.Opaque)
            {
                // JPEG has no alpha channel: put transparent pixels on white instead of black.
                flattened = SkiaImageTransformer.Compose(bitmap, SKColors.White);
                bitmap = flattened;
            }

            try
            {
                using var data = bitmap.Encode(format.EncodedFormat, Quality ?? format.DefaultQuality)
                    ?? throw new InvalidOperationException($"The image could not be encoded as {format.Name}.");
                data.SaveTo(stream);
            }
            finally
            {
                flattened?.Dispose();
            }

            return this;
        }

        /// <inheritdoc/>
        public IImage Save(string path)
        {
            Guard.NotEmpty(path, nameof(path));

            var dir = Path.GetDirectoryName(path);
            if (dir.HasValue())
            {
                System.IO.Directory.CreateDirectory(dir);
            }

            using var stream = File.Create(path);
            return Save(stream);
        }

        protected override void OnDispose(bool disposing)
        {
            if (disposing)
            {
                Bitmap?.Dispose();
                Bitmap = null;
            }
        }
    }
}
