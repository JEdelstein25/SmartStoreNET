using Microsoft.AspNetCore.Mvc;
using SmartStore.Services.Pdf;

namespace SmartStore.Web.Framework.Pdf
{
    public class PdfPartialViewContent : PdfHtmlContent
    {
        public PdfPartialViewContent(string partialViewName, object model, Controller controller)
            : base(PdfViewContent.ViewToString(partialViewName, model, true, controller, false))
        {
        }
    }
}
