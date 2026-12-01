using System;
using System.IO;
using SkiaSharp;

namespace SmartStore.Services.Media.Imaging.Impl
{
    /// <summary>
    /// Loads JPEG, PNG, WebP, GIF and BMP images with SkiaSharp.
    /// </summary>
    public class SkiaImageFactory : IImageFactory
    {
        public bool IsSupportedImage(string extension)
        {
            return SkiaImageFormat.FromExtension(extension) != null;
        }

        public IImageFormat GetImageFormat(string extension)
        {
            return SkiaImageFormat.FromExtension(extension);
        }

        public IProcessableImage LoadImage(string path, bool preserveExif = false)
        {
            Guard.NotEmpty(path, nameof(path));
            return Decode(File.ReadAllBytes(path));
        }

        public IProcessableImage LoadImage(Stream stream, bool preserveExif = false)
        {
            Guard.NotNull(stream, nameof(stream));

            // Copy the data, so that Skia neither keeps nor disposes the caller's stream.
            using var memStream = new MemoryStream();
            stream.CopyTo(memStream);
            return Decode(memStream.ToArray());
        }

        private static IProcessableImage Decode(byte[] buffer)
        {
            using var data = SKData.CreateCopy(buffer);
            using var codec = SKCodec.Create(data)
                ?? throw new InvalidDataException("The image data is in an unknown or corrupt format.");

            var format = SkiaImageFormat.FromEncodedFormat(codec.EncodedFormat)
                ?? throw new NotSupportedException($"Images in {codec.EncodedFormat} format cannot be processed.");

            var info = codec.Info.WithColorType(SKImageInfo.PlatformColorType).WithColorSpace(null);
            if (info.AlphaType == SKAlphaType.Unpremul)
            {
                info = info.WithAlphaType(SKAlphaType.Premul);
            }

            var bitmap = new SKBitmap(info);
            var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
            if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
            {
                bitmap.Dispose();
                throw new InvalidDataException($"The image could not be decoded: {result}.");
            }

            return new SkiaImage(bitmap, format);
        }
    }
}
