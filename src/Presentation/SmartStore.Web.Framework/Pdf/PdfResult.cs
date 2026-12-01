using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Services.Pdf;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Pdf
{
    public class PdfResult : IActionResult
    {
        private const string ContentType = "application/pdf";

        public PdfResult(IPdfConverter converter, PdfConvertSettings settings)
        {
            Guard.NotNull(converter, nameof(converter));

            this.Converter = converter;
            this.Settings = settings ?? new PdfConvertSettings();
        }

        protected IPdfConverter Converter { get; set; }

        protected PdfConvertSettings Settings { get; set; }

        /// <summary>
        /// The name of the generated PDF file.
        /// </summary>
        public string FileName { get; set; }

        public Task ExecuteResultAsync(ActionContext context)
        {
            var buffer = Converter.Convert(Settings);

            // FileContentResult sets Content-Type and, with a name, Content-Disposition: attachment.
            var result = new FileContentResult(buffer, ContentType);
            if (FileName.HasValue())
            {
                result.FileDownloadName = PathHelper.SanitizeFileName(FileName);
            }

            return result.ExecuteResultAsync(context);
        }
    }
}
