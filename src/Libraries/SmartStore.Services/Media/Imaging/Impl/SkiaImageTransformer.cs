using System;
using System.Drawing;
using SkiaSharp;

namespace SmartStore.Services.Media.Imaging.Impl
{
    /// <summary>
    /// Applies transforms to a <see cref="SkiaImage"/>. The resize, format, quality and
    /// background color transforms are the ones the application uses; effects that nothing
    /// in SmartStore calls throw <see cref="NotSupportedException"/>.
    /// </summary>
    internal class SkiaImageTransformer : IImageTransformer
    {
        private static readonly SKSamplingOptions _cubic = new SKSamplingOptions(SKCubicResampler.Mitchell);
        private static readonly SKSamplingOptions _linear = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);

        private readonly SkiaImage _image;

        public SkiaImageTransformer(SkiaImage image)
        {
            _image = image;
        }

        public IImageTransformer Resize(ResizeOptions options)
        {
            Guard.NotNull(options, nameof(options));

            var bounds = ResizeHelper.Calculate(_image.Size, options);
            if (bounds == null)
            {
                return this;
            }

            var (canvasSize, target) = bounds.Value;
            var source = _image.Bitmap;
            var scaled = Scale(source, target.Width, target.Height);

            try
            {
                var info = new SKImageInfo(canvasSize.Width, canvasSize.Height, source.ColorType, SKAlphaType.Premul);
                var result = new SKBitmap(info);
                using (var canvas = new SKCanvas(result))
                {
                    canvas.Clear(SKColors.Transparent);
                    Draw(canvas, scaled, target.X, target.Y);
                }

                Replace(result);
            }
            finally
            {
                if (scaled != source)
                {
                    scaled.Dispose();
                }
            }

            return this;
        }

        /// <summary>
        /// Scales a bitmap with a bicubic filter. Large reductions are halved with a linear filter
        /// first, so that the cubic filter does not skip source pixels (which causes aliasing).
        /// </summary>
        private static SKBitmap Scale(SKBitmap source, int width, int height)
        {
            if (source.Width == width && source.Height == height)
            {
                return source;
            }

            var current = source;
            while (current.Width / 2 >= width && current.Height / 2 >= height)
            {
                var half = current.Resize(current.Info.WithSize(current.Width / 2, current.Height / 2), _linear);
                if (current != source)
                {
                    current.Dispose();
                }

                current = half;
            }

            var result = current.Resize(current.Info.WithSize(width, height), _cubic);
            if (current != source)
            {
                current.Dispose();
            }

            return result;
        }

        public IImageTransformer BackgroundColor(Color color)
        {
            Replace(Compose(_image.Bitmap, new SKColor(color.R, color.G, color.B, color.A)));
            return this;
        }

        /// <summary>
        /// Draws a bitmap over a solid background color.
        /// </summary>
        internal static SKBitmap Compose(SKBitmap source, SKColor background)
        {
            var result = new SKBitmap(source.Info.WithAlphaType(background.Alpha == 255 ? SKAlphaType.Opaque : SKAlphaType.Premul));
            using var canvas = new SKCanvas(result);
            canvas.Clear(background);
            Draw(canvas, source, 0, 0);
            return result;
        }

        public IImageTransformer Format(IImageFormat format)
        {
            _image.Format = format;
            return this;
        }

        public IImageTransformer Quality(int percentage)
        {
            _image.Quality = Math.Max(1, Math.Min(100, percentage));
            return this;
        }

        public IImageTransformer BitDepth(BitDepth bitDepth)
        {
            // Skia keeps 32-bit pixels in memory; the encoder picks the output depth.
            _image.BitDepth = bitDepth;
            return this;
        }

        public IImageTransformer Crop(Rectangle rect)
        {
            var bounds = SKRectI.Intersect(new SKRectI(rect.Left, rect.Top, rect.Right, rect.Bottom), new SKRectI(0, 0, _image.Size.Width, _image.Size.Height));
            if (bounds.IsEmpty)
            {
                throw new ArgumentException("The crop rectangle lies outside the image.", nameof(rect));
            }

            var result = new SKBitmap(_image.Bitmap.Info.WithSize(bounds.Width, bounds.Height));
            using (var canvas = new SKCanvas(result))
            {
                canvas.Clear(SKColors.Transparent);
                Draw(canvas, _image.Bitmap, -bounds.Left, -bounds.Top);
            }

            Replace(result);
            return this;
        }

        public IImageTransformer Flip(bool flipVertically = false, bool flipBoth = false)
        {
            var source = _image.Bitmap;
            var result = new SKBitmap(source.Info);
            using (var canvas = new SKCanvas(result))
            {
                canvas.Clear(SKColors.Transparent);
                var sx = flipBoth || !flipVertically ? -1 : 1;
                var sy = flipBoth || flipVertically ? -1 : 1;
                canvas.Scale(sx, sy, source.Width / 2f, source.Height / 2f);
                Draw(canvas, source, 0, 0);
            }

            Replace(result);
            return this;
        }

        public IImageTransformer Rotate(float degrees, bool bounded = false, bool keepSize = false)
        {
            var source = _image.Bitmap;
            int width = source.Width, height = source.Height;

            if (!bounded)
            {
                // Expand the canvas to fit the rotated image.
                var radians = degrees * Math.PI / 180;
                var cos = Math.Abs(Math.Cos(radians));
                var sin = Math.Abs(Math.Sin(radians));
                width = (int)Math.Ceiling(source.Width * cos + source.Height * sin);
                height = (int)Math.Ceiling(source.Width * sin + source.Height * cos);
            }

            var result = new SKBitmap(source.Info.WithSize(width, height).WithAlphaType(SKAlphaType.Premul));
            using (var canvas = new SKCanvas(result))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Translate(width / 2f, height / 2f);
                canvas.RotateDegrees(degrees);

                if (bounded && keepSize)
                {
                    // Zoom so that the rotated image covers the whole canvas.
                    var radians = degrees * Math.PI / 180;
                    var cos = Math.Abs(Math.Cos(radians));
                    var sin = Math.Abs(Math.Sin(radians));
                    var zoom = (float)Math.Max((width * cos + height * sin) / width, (width * sin + height * cos) / height);
                    canvas.Scale(zoom);
                }

                using var paint = new SKPaint { IsAntialias = true };
                using var image = SKImage.FromBitmap(source);
                canvas.DrawImage(image, -source.Width / 2f, -source.Height / 2f, _linear, paint);
            }

            Replace(result);
            return this;
        }

        public IImageTransformer Alpha(int percentage)
        {
            var source = _image.Bitmap;
            var result = new SKBitmap(source.Info.WithAlphaType(SKAlphaType.Premul));
            using (var canvas = new SKCanvas(result))
            using (var paint = new SKPaint { Color = SKColors.Black.WithAlpha((byte)Math.Round(255 * Math.Max(0, Math.Min(100, percentage)) / 100f)) })
            {
                canvas.Clear(SKColors.Transparent);
                Draw(canvas, source, 0, 0, paint);
            }

            Replace(result);
            return this;
        }

        public IImageTransformer GaussianBlur(int size)
        {
            var source = _image.Bitmap;
            var result = new SKBitmap(source.Info);
            using (var canvas = new SKCanvas(result))
            using (var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(1.4f * size / 3, 1.4f * size / 3) })
            {
                canvas.Clear(SKColors.Transparent);
                Draw(canvas, source, 0, 0, paint);
            }

            Replace(result);
            return this;
        }

        public IImageTransformer Overlay(IImage image, Size size, int opacity, Point? position)
        {
            if (image is not SkiaImage overlay)
            {
                throw new ArgumentException($"Passed image type must be '{typeof(SkiaImage)}'.", nameof(image));
            }

            var source = _image.Bitmap;
            var layerSize = size.IsEmpty ? overlay.Size : size;
            var point = position ?? new Point((source.Width - layerSize.Width) / 2, (source.Height - layerSize.Height) / 2);

            var result = new SKBitmap(source.Info.WithAlphaType(SKAlphaType.Premul));
            using (var canvas = new SKCanvas(result))
            using (var paint = new SKPaint { Color = SKColors.Black.WithAlpha((byte)Math.Round(255 * Math.Max(0, Math.Min(100, opacity)) / 100f)) })
            {
                canvas.Clear(SKColors.Transparent);
                Draw(canvas, source, 0, 0);
                using var layer = SKImage.FromBitmap(overlay.Bitmap);
                canvas.DrawImage(layer, SKRect.Create(point.X, point.Y, layerSize.Width, layerSize.Height), _cubic, paint);
            }

            Replace(result);
            return this;
        }

        public IImageTransformer Brightness(int percentage) => throw NotSupported(nameof(Brightness));
        public IImageTransformer Contrast(int percentage) => throw NotSupported(nameof(Contrast));
        public IImageTransformer EntropyCrop(byte threshold = 128) => throw NotSupported(nameof(EntropyCrop));
        public IImageTransformer Gamma(float value) => throw NotSupported(nameof(Gamma));
        public IImageTransformer GaussianSharpen(int size) => throw NotSupported(nameof(GaussianSharpen));
        public IImageTransformer Hue(int degrees, bool rotate = false) => throw NotSupported(nameof(Hue));
        public IImageTransformer Mask(IImage image, Size size, int opacity, Point? position) => throw NotSupported(nameof(Mask));
        public IImageTransformer RoundedCorners(int radius) => throw NotSupported(nameof(RoundedCorners));
        public IImageTransformer Saturation(int percentage) => throw NotSupported(nameof(Saturation));
        public IImageTransformer Tint(Color color) => throw NotSupported(nameof(Tint));
        public IImageTransformer Vignette(Color? color = null) => throw NotSupported(nameof(Vignette));

        private static NotSupportedException NotSupported(string transform)
            => new NotSupportedException($"The SkiaSharp image processor does not implement the '{transform}' transform.");

        private static void Draw(SKCanvas canvas, SKBitmap bitmap, float x, float y, SKPaint paint = null)
        {
            using var image = SKImage.FromBitmap(bitmap);
            canvas.DrawImage(image, x, y, SKSamplingOptions.Default, paint);
        }

        private void Replace(SKBitmap bitmap)
        {
            _image.Bitmap.Dispose();
            _image.Bitmap = bitmap;
        }
    }
}
