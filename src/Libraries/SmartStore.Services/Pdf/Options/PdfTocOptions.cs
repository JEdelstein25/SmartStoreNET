using System;
using WkHtmlToPdfDotNet;

namespace SmartStore.Services.Pdf
{
    public class PdfTocOptions : PdfPageOptions
    {
        public PdfTocOptions()
            : base()
        {
        }

        /// <summary>
        /// TOC creation enabled
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// The header text of the toc (default Table of Contents)
        /// </summary>
        public string TocHeaderText { get; set; }

        /// <summary>
        /// Do not use dotted lines in the toc
        /// </summary>
        public bool DisableDottedLines { get; set; }

        /// <summary>
        /// Do not link from toc to sections
        /// </summary>
        public bool DisableTocLinks { get; set; }

        /// <summary>
        /// For each level of headings in the toc indent by this length (default 1em)
        /// </summary>
        public string TocLevelIndendation { get; set; }

        /// <summary>
        /// For each level of headings in the toc the font is scaled by this factor (default 0.8)
        /// </summary>
        public float? TocTextSizeShrink { get; set; }


        public override void Apply(string flag, ObjectSettings settings)
        {
            if (settings is PdfTocSettings toc)
            {
                if (TocHeaderText.HasValue())
                {
                    toc.CaptionText = TocHeaderText;
                }

                toc.UseDottedLines = !DisableDottedLines;

                if (DisableTocLinks)
                {
                    toc.ForwardLinks = false;
                }

                if (TocLevelIndendation.HasValue())
                {
                    toc.Indentation = TocLevelIndendation;
                }

                if (TocTextSizeShrink.HasValue)
                {
                    toc.FontScale = TocTextSizeShrink.Value;
                }
            }

            base.Apply(flag, settings);
        }
    }

    /// <summary>
    /// Table of contents object, with the wkhtmltopdf TOC settings that <see cref="TableOfContentsSettings"/> lacks.
    /// </summary>
    public class PdfTocSettings : TableOfContentsSettings
    {
        [WkHtml("toc.forwardLinks")]
        public bool? ForwardLinks { get; set; }

        [WkHtml("toc.indentation")]
        public string Indentation { get; set; }

        [WkHtml("toc.fontScale")]
        public double? FontScale { get; set; }
    }
}
