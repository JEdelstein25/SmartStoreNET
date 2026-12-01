using System;
using WkHtmlToPdfDotNet;

namespace SmartStore.Services.Pdf
{
    public class PdfHeaderFooterOptions : IPdfOptions
    {

        public PdfHeaderFooterOptions()
        {
            Spacing = 5;
            FontSize = 10;
        }

        /// <summary>
        /// Spacing between footer and content in mm (default 0)
        /// </summary>
        public float? Spacing { get; set; }

        /// <summary>
        /// Display line below the header / above the footer
        /// </summary>
        public bool ShowLine { get; set; }

        /// <summary>
        /// Set font name (default Arial)
        /// </summary>
        public string FontName { get; set; }

        /// <summary>
        /// Set font size (default 12)
        /// </summary>
        public float? FontSize { get; set; }

        /// <summary>
        /// Left aligned text
        /// </summary>
        public string TextLeft { get; set; }

        /// <summary>
        /// Centered text
        /// </summary>
        public string TextCenter { get; set; }

        /// <summary>
        /// Right aligned text
        /// </summary>
        public string TextRight { get; set; }

        public bool HasText => TextLeft.HasValue() || TextCenter.HasValue() || TextRight.HasValue();

        public void Apply(string flag, ObjectSettings settings)
        {
            var spacing = (double?)Spacing;
            var line = ShowLine ? true : (bool?)null;
            var fontName = HasText ? FontName.NullEmpty() : null;
            var fontSize = HasText && FontSize.HasValue ? (int)Math.Round(FontSize.Value) : (int?)null;

            if (flag.IsCaseInsensitiveEqual("header"))
            {
                var header = settings.HeaderSettings;
                header.Spacing = spacing;
                header.Line = line;
                header.FontName = fontName;
                header.FontSize = fontSize;
                header.Left = TextLeft.NullEmpty();
                header.Center = TextCenter.NullEmpty();
                header.Right = TextRight.NullEmpty();
            }
            else
            {
                var footer = settings.FooterSettings;
                footer.Spacing = spacing;
                footer.Line = line;
                footer.FontName = fontName;
                footer.FontSize = fontSize;
                footer.Left = TextLeft.NullEmpty();
                footer.Center = TextCenter.NullEmpty();
                footer.Right = TextRight.NullEmpty();
            }
        }

    }
}
