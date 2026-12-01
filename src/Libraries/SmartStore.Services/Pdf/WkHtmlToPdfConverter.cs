using System;
using System.Collections.Generic;
using System.Globalization;
using SmartStore.Core.Logging;
using WkHtmlToPdfDotNet;

namespace SmartStore.Services.Pdf
{
    public class WkHtmlToPdfConverter : IPdfConverter
    {
        // libwkhtmltox can be initialized only once per process and must always be called from the same thread.
        // SynchronizedConverter runs every conversion on its own dedicated thread.
        private static readonly Lazy<SynchronizedConverter> _converter = new Lazy<SynchronizedConverter>(() =>
        {
            var converter = new SynchronizedConverter(new PdfTools());
            converter.Error += (sender, e) => (e.Document as ConversionDocument)?.Errors.Add(e.Message);
            converter.Warning += (sender, e) => (e.Document as ConversionDocument)?.Warnings.Add(e.Message);
            return converter;
        });

        public WkHtmlToPdfConverter()
        {
            Logger = NullLogger.Instance;
        }

        public ILogger Logger { get; set; }


        public byte[] Convert(PdfConvertSettings settings)
        {
            Guard.NotNull(settings, nameof(settings));
            if (settings.Page == null)
            {
                throw Error.InvalidOperation("The 'Page' property of the 'settings' argument cannot be null.");
            }

            try
            {
                var document = CreateDocument(settings);

                Logger.DebugFormat("Generating PDF from {0}.", settings.Page.Kind == PdfContentKind.Url ? "URL '" + document.Objects[document.Objects.Count - 1].Page + "'" : "HTML");

                var pdf = _converter.Value.Convert(document);

                foreach (var warning in document.Warnings)
                {
                    Logger.Warn("wkhtmltopdf: " + warning);
                }

                if (pdf.Length == 0)
                {
                    throw Error.InvalidOperation("wkhtmltopdf failed to generate the PDF. " + string.Join(" ", document.Errors));
                }

                return pdf;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Html to Pdf conversion error");
                throw;
            }
            finally
            {
                TeardownContent(settings.Cover);
                TeardownContent(settings.Footer);
                TeardownContent(settings.Header);
                TeardownContent(settings.Page);
            }
        }

        private void TeardownContent(IPdfContent content)
        {
            if (content != null)
                content.Teardown();
        }

        internal ConversionDocument CreateDocument(PdfConvertSettings settings)
        {
            // Global options
            var document = new ConversionDocument();
            var global = document.GlobalSettings;

            global.ColorMode = settings.Grayscale ? ColorMode.Grayscale : ColorMode.Color;
            document.Resolution = settings.LowQuality ? "screen" : null;
            global.DocumentTitle = settings.Title.NullEmpty();
            global.PaperSize = CreatePaperSize(settings);

            if (settings.Orientation != PdfPagePrientation.Default)
            {
                global.Orientation = settings.Orientation == PdfPagePrientation.Landscape ? Orientation.Landscape : Orientation.Portrait;
            }

            if (settings.Margins != null)
            {
                global.Margins.Bottom = settings.Margins.Bottom;
                global.Margins.Left = settings.Margins.Left;
                global.Margins.Right = settings.Margins.Right;
                global.Margins.Top = settings.Margins.Top;
            }

            // Cover content & options. Like the wkhtmltopdf "cover" command, the cover has no header and footer and is not in the outline.
            if (settings.Cover != null)
            {
                var path = settings.Cover.Process("cover");
                if (path.HasValue())
                {
                    var cover = new ObjectSettings { Page = path, IncludeInOutline = false };
                    settings.Cover.Apply("cover", cover);
                    settings.CoverOptions?.Apply("cover", cover);
                    document.Objects.Add(cover);
                }
            }

            // Toc options
            if (settings.TocOptions != null && settings.TocOptions.Enabled)
            {
                var toc = new PdfTocSettings();
                settings.TocOptions.Apply("toc", toc);
                document.Objects.Add(toc);
            }

            // Page content & options
            var page = new ObjectSettings();
            var input = settings.Page.Process("page");
            if (settings.Page.Kind == PdfContentKind.Url)
            {
                page.Page = input;
            }
            else
            {
                page.HtmlContent = input;
            }

            settings.Page.Apply("page", page);
            settings.PageOptions?.Apply("page", page);

            // Header content & options
            if (settings.Header != null)
            {
                var path = settings.Header.Process("header");
                if (path.HasValue())
                {
                    page.HeaderSettings.HtmlUrl = path;
                    settings.Header.Apply("header", page);
                }
            }
            if (settings.HeaderOptions != null && (settings.Header != null || settings.HeaderOptions.HasText))
            {
                settings.HeaderOptions.Apply("header", page);
            }

            // Footer content & options
            if (settings.Footer != null)
            {
                var path = settings.Footer.Process("footer");
                if (path.HasValue())
                {
                    page.FooterSettings.HtmlUrl = path;
                    settings.Footer.Apply("footer", page);
                }
            }
            if (settings.FooterOptions != null && (settings.Footer != null || settings.FooterOptions.HasText))
            {
                settings.FooterOptions.Apply("footer", page);
            }

            document.Objects.Add(page);

            return document;
        }

        private static PechkinPaperSize CreatePaperSize(PdfConvertSettings settings)
        {
            PechkinPaperSize size = settings.Size switch
            {
                PdfPageSize.A3 => PaperKind.A3,
                PdfPageSize.Letter => PaperKind.Letter,
                // A4 is also the wkhtmltopdf default.
                _ => PaperKind.A4
            };

            if (settings.PageWidth.HasValue || settings.PageHeight.HasValue)
            {
                size = new PechkinPaperSize(
                    settings.PageWidth.HasValue ? Millimeters(settings.PageWidth.Value) : size.Width,
                    settings.PageHeight.HasValue ? Millimeters(settings.PageHeight.Value) : size.Height);
            }

            return size;
        }

        private static string Millimeters(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture) + "mm";
        }

        internal class ConversionDocument : HtmlToPdfDocument
        {
            // A global setting that GlobalSettings lacks. It is declared here because subclassing GlobalSettings
            // would hide its private properties (such as the paper size) from the converter.

            /// <summary>
            /// "screen" for the low quality output of wkhtmltopdf's --lowquality option.
            /// </summary>
            [WkHtml("resolution")]
            public string Resolution { get; set; }

            public List<string> Errors { get; } = new List<string>();
            public List<string> Warnings { get; } = new List<string>();
        }
    }
}
