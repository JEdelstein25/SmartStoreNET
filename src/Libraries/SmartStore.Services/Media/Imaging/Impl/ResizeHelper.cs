// Target size and placement rules ported from ImageProcessor 2.8 (Imaging/Resizer.cs and
// Imaging/ResizeHelper.cs, Copyright (c) James Jackson-South, Apache License 2.0), so that
// thumbnails keep the dimensions the legacy processor produced.

using System;
using System.Drawing;

namespace SmartStore.Services.Media.Imaging.Impl
{
    internal static class ResizeHelper
    {
        /// <summary>
        /// Calculates the canvas size and the rectangle the source is drawn into,
        /// or returns <c>null</c> when the image must stay as it is.
        /// </summary>
        public static (Size Canvas, Rectangle Target)? Calculate(Size source, ResizeOptions options)
        {
            int width = options.Size.Width;
            int height = options.Size.Height;

            // Keep the aspect ratio when only one dimension is given.
            if (width == 0 && height > 0)
            {
                width = (int)Math.Max(1, Math.Round(source.Width * height / (float)source.Height));
            }

            if (height == 0 && width > 0)
            {
                height = (int)Math.Max(1, Math.Round(source.Height * width / (float)source.Width));
            }

            if (width <= 0 || height <= 0)
            {
                return null;
            }

            var (canvas, target) = CalculateTargetLocationAndBounds(source, options, width, height);

            int maxWidth = int.MaxValue;
            int maxHeight = int.MaxValue;
            bool upscale = options.Upscale || options.ResizeMode == ResizeMode.BoxPad;

            if (options.ResizeMode == ResizeMode.Min)
            {
                maxWidth = source.Width;
                maxHeight = source.Height;
                upscale = false;
            }

            if (canvas.Width <= 0 || canvas.Height <= 0 || canvas.Width > maxWidth || canvas.Height > maxHeight)
            {
                return null;
            }

            if ((canvas.Width > source.Width || canvas.Height > source.Height) && !upscale && options.ResizeMode != ResizeMode.Stretch)
            {
                return null;
            }

            return (canvas, target);
        }

        private static (Size, Rectangle) CalculateTargetLocationAndBounds(Size source, ResizeOptions options, int width, int height)
        {
            switch (options.ResizeMode)
            {
                case ResizeMode.Crop:
                    return CalculateCropRectangle(source, options, width, height);
                case ResizeMode.Pad:
                    return CalculatePadRectangle(source, options.AnchorPosition, width, height);
                case ResizeMode.BoxPad:
                    return CalculateBoxPadRectangle(source, options.AnchorPosition, width, height);
                case ResizeMode.Max:
                    return CalculateMaxRectangle(source, width, height);
                case ResizeMode.Min:
                    return CalculateMinRectangle(source, width, height);
                default:
                    return (new Size(width, height), new Rectangle(0, 0, width, height));
            }
        }

        private static (Size, Rectangle) CalculateBoxPadRectangle(Size source, AnchorPosition anchor, int width, int height)
        {
            int sourceWidth = source.Width;
            int sourceHeight = source.Height;

            // Only place the unscaled source when upscaling; otherwise behave like Pad.
            if (sourceWidth < width && sourceHeight < height)
            {
                int x, y;
                switch (anchor)
                {
                    case AnchorPosition.Left: y = (height - sourceHeight) / 2; x = 0; break;
                    case AnchorPosition.Right: y = (height - sourceHeight) / 2; x = width - sourceWidth; break;
                    case AnchorPosition.TopRight: y = 0; x = width - sourceWidth; break;
                    case AnchorPosition.Top: y = 0; x = (width - sourceWidth) / 2; break;
                    case AnchorPosition.TopLeft: y = 0; x = 0; break;
                    case AnchorPosition.BottomRight: y = height - sourceHeight; x = width - sourceWidth; break;
                    case AnchorPosition.Bottom: y = height - sourceHeight; x = (width - sourceWidth) / 2; break;
                    case AnchorPosition.BottomLeft: y = height - sourceHeight; x = 0; break;
                    default: y = (height - sourceHeight) / 2; x = (width - sourceWidth) / 2; break;
                }

                return (new Size(width, height), new Rectangle(x, y, sourceWidth, sourceHeight));
            }

            return CalculatePadRectangle(source, anchor, width, height);
        }

        private static (Size, Rectangle) CalculateCropRectangle(Size source, ResizeOptions options, int width, int height)
        {
            int sourceWidth = source.Width;
            int sourceHeight = source.Height;
            int targetX = 0, targetY = 0, targetWidth = width, targetHeight = height;

            float percentHeight = Math.Abs(height / (float)sourceHeight);
            float percentWidth = Math.Abs(width / (float)sourceWidth);

            // CenterCoordinates are { y, x } fractions of the source.
            var center = options.CenterCoordinates?.Length == 2 ? options.CenterCoordinates : null;

            if (percentHeight < percentWidth)
            {
                float ratio = percentWidth;

                if (center != null)
                {
                    targetY = (int)Math.Round(-(ratio * sourceHeight) * center[0] + (height / 2F));
                    targetY = Math.Min(0, Math.Max(targetY, (int)Math.Round(height - (sourceHeight * ratio))));
                }
                else
                {
                    switch (options.AnchorPosition)
                    {
                        case AnchorPosition.Top:
                        case AnchorPosition.TopLeft:
                        case AnchorPosition.TopRight:
                            targetY = 0;
                            break;
                        case AnchorPosition.Bottom:
                        case AnchorPosition.BottomLeft:
                        case AnchorPosition.BottomRight:
                            targetY = (int)Math.Round(height - (sourceHeight * ratio));
                            break;
                        default:
                            targetY = (int)Math.Round((height - (sourceHeight * ratio)) / 2F);
                            break;
                    }
                }

                targetHeight = (int)Math.Ceiling(sourceHeight * percentWidth);
            }
            else
            {
                float ratio = percentHeight;

                if (center != null)
                {
                    targetX = (int)Math.Round(-(ratio * sourceWidth) * center[1] + (width / 2F));
                    targetX = Math.Min(0, Math.Max(targetX, (int)Math.Round(width - (sourceWidth * ratio))));
                }
                else
                {
                    switch (options.AnchorPosition)
                    {
                        case AnchorPosition.Left:
                        case AnchorPosition.TopLeft:
                        case AnchorPosition.BottomLeft:
                            targetX = 0;
                            break;
                        case AnchorPosition.Right:
                        case AnchorPosition.TopRight:
                        case AnchorPosition.BottomRight:
                            targetX = (int)Math.Round(width - (sourceWidth * ratio));
                            break;
                        default:
                            targetX = (int)Math.Round((width - (sourceWidth * ratio)) / 2F);
                            break;
                    }
                }

                targetWidth = (int)Math.Ceiling(sourceWidth * percentHeight);
            }

            return (new Size(width, height), new Rectangle(targetX, targetY, targetWidth, targetHeight));
        }

        private static (Size, Rectangle) CalculateMaxRectangle(Size source, int width, int height)
        {
            int targetWidth = width;
            int targetHeight = height;

            float percentHeight = Math.Abs(height / (float)source.Height);
            float percentWidth = Math.Abs(width / (float)source.Width);

            if (source.Height / (float)source.Width < height / (float)width)
            {
                targetHeight = (int)Math.Round(source.Height * percentWidth);
            }
            else
            {
                targetWidth = (int)Math.Round(source.Width * percentHeight);
            }

            return (new Size(targetWidth, targetHeight), new Rectangle(0, 0, targetWidth, targetHeight));
        }

        private static (Size, Rectangle) CalculateMinRectangle(Size source, int width, int height)
        {
            int sourceWidth = source.Width;
            int sourceHeight = source.Height;
            int targetWidth = width;
            int targetHeight = height;

            if (width > sourceWidth || height > sourceHeight)
            {
                return (source, new Rectangle(0, 0, sourceWidth, sourceHeight));
            }

            int widthDiff = sourceWidth - width;
            int heightDiff = sourceHeight - height;

            if (widthDiff < heightDiff)
            {
                targetHeight = (int)Math.Round(width * ((float)sourceHeight / sourceWidth));
            }
            else if (widthDiff > heightDiff)
            {
                targetWidth = (int)Math.Round(height * ((float)sourceWidth / sourceHeight));
            }
            else if (height > width)
            {
                targetHeight = (int)Math.Round(sourceHeight * Math.Abs(width / (float)sourceWidth));
            }
            else
            {
                targetWidth = (int)Math.Round(sourceWidth * Math.Abs(height / (float)sourceHeight));
            }

            return (new Size(targetWidth, targetHeight), new Rectangle(0, 0, targetWidth, targetHeight));
        }

        private static (Size, Rectangle) CalculatePadRectangle(Size source, AnchorPosition anchor, int width, int height)
        {
            int sourceWidth = source.Width;
            int sourceHeight = source.Height;
            int targetX = 0, targetY = 0, targetWidth = width, targetHeight = height;

            float percentHeight = Math.Abs(height / (float)sourceHeight);
            float percentWidth = Math.Abs(width / (float)sourceWidth);

            if (percentHeight < percentWidth)
            {
                float ratio = percentHeight;
                targetWidth = (int)Math.Round(sourceWidth * percentHeight);

                switch (anchor)
                {
                    case AnchorPosition.Left:
                    case AnchorPosition.TopLeft:
                    case AnchorPosition.BottomLeft:
                        targetX = 0;
                        break;
                    case AnchorPosition.Right:
                    case AnchorPosition.TopRight:
                    case AnchorPosition.BottomRight:
                        targetX = (int)Math.Round(width - (sourceWidth * ratio));
                        break;
                    default:
                        targetX = (int)Math.Round((width - (sourceWidth * ratio)) / 2F);
                        break;
                }
            }
            else
            {
                float ratio = percentWidth;
                targetHeight = (int)Math.Round(sourceHeight * percentWidth);

                switch (anchor)
                {
                    case AnchorPosition.Top:
                    case AnchorPosition.TopLeft:
                    case AnchorPosition.TopRight:
                        targetY = 0;
                        break;
                    case AnchorPosition.Bottom:
                    case AnchorPosition.BottomLeft:
                    case AnchorPosition.BottomRight:
                        targetY = (int)Math.Round(height - (sourceHeight * ratio));
                        break;
                    default:
                        targetY = (int)Math.Round((height - (sourceHeight * ratio)) / 2F);
                        break;
                }
            }

            return (new Size(width, height), new Rectangle(targetX, targetY, targetWidth, targetHeight));
        }
    }
}
