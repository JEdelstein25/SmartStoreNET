using System;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Services.Pdf;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Pdf
{
    /// <summary>
    /// The HTML of a view of <paramref name="controller"/>. ASP.NET Core has no master name: the view sets its layout.
    /// </summary>
    public class PdfViewContent : PdfHtmlContent
    {
        public PdfViewContent(string viewName, object model, Controller controller)
            : base(ViewToString(viewName, model, false, controller, true))
        {
        }

        protected internal static string ViewToString(string viewName, object model, bool isPartial, Controller controller, bool throwOnError)
        {
            Guard.NotNull(controller, nameof(controller));

            string html = null;

            try
            {
                html = isPartial
                    ? controller.RenderPartialViewToString(viewName, model)
                    : controller.RenderViewToString(viewName, model);
            }
            catch (Exception)
            {
                if (throwOnError)
                {
                    throw;
                }
                else
                {
                    return null;
                }
            }

            return html;
        }
    }
}
