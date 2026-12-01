using System;
using WkHtmlToPdfDotNet;

namespace SmartStore.Services.Pdf
{
    public class PdfPageOptions : IPdfOptions
    {

        public PdfPageOptions()
        {
            this.Zoom = 1f;
            this.UsePrintMediaType = true;
        }

        /// <summary>
        /// Get or set zoom factor 
        /// </summary>
        public float Zoom { get; set; }

        /// <summary>
        /// Indicates whether the page background should be disabled.
        /// </summary>
        public bool BackgroundDisabled { get; set; }

        /// <summary>
        /// Use print media-type instead of screen
        /// </summary>
        public bool UsePrintMediaType { get; set; }

        /// <summary>
        /// Specifies a user style sheet to load with every page
        /// </summary>
        public string UserStylesheetUrl { get; set; }

        public virtual void Apply(string flag, ObjectSettings settings)
        {
            if (UserStylesheetUrl.HasValue())
            {
                settings.WebSettings.UserStyleSheet = UserStylesheetUrl;
            }

            if (UsePrintMediaType)
            {
                settings.WebSettings.PrintMediaType = true;
            }

            if (BackgroundDisabled)
            {
                settings.WebSettings.Background = false;
            }

            if (Zoom != 1)
            {
                settings.LoadSettings.ZoomFactor = Zoom;
            }
        }

    }
}
