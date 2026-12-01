using System.Collections.Generic;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Orders;
using SmartStore.Services;
using SmartStore.Services.Pdf;
using SmartStore.Utilities;
using SmartStore.Web.Controllers;
using SmartStore.Web.Framework.Pdf;
using SmartStore.Web.Models.Order;

namespace SmartStore.WebApi.Services
{
    /// <summary>
    /// Renders the order PDF as the storefront's OrderController.Print does: the order print view as the page,
    /// Common/PdfReceiptHeader and Common/PdfReceiptFooter as header and footer URLs.
    /// </summary>
    public class WebApiPdfHelper
    {
        private readonly ICommonServices _services;
        private readonly IPdfConverter _pdfConverter;
        private readonly OrderHelper _orderHelper;

        public WebApiPdfHelper(
            ICommonServices services,
            IPdfConverter pdfConverter,
            OrderHelper orderHelper)
        {
            _services = services;
            _pdfConverter = pdfConverter;
            _orderHelper = orderHelper;
        }

        /// <summary>
        /// PdfViewContent renders views of an MVC controller. The API's controllers are not, so a controller
        /// shares the request's ActionContext to render the storefront's view.
        /// </summary>
        private sealed class ViewRenderController : Controller
        {
        }

        public byte[] OrderToPdf(Order order, ActionContext actionContext)
        {
            Guard.NotNull(order, nameof(order));
            Guard.NotNull(actionContext, nameof(actionContext));

            var controller = new ViewRenderController { ControllerContext = new ControllerContext(actionContext) };
            controller.ViewBag.PdfMode = true;

            var pdfSettings = _services.Settings.LoadSetting<PdfSettings>(order.StoreId);
            var routeValues = new RouteValueDictionary
            {
                ["storeId"] = order.StoreId,
                ["lid"] = _services.WorkContext.WorkingLanguage.Id,
                ["area"] = ""
            };

            var model = _orderHelper.PrepareOrderDetailsModel(order);
            var models = new List<OrderDetailsModel> { model };

            var settings = new PdfConvertSettings
            {
                Size = pdfSettings.LetterPageSizeEnabled ? PdfPageSize.Letter : PdfPageSize.A4,
                Margins = new PdfPageMargins { Top = 35, Bottom = 35 },
                Page = new PdfViewContent(OrderHelper.OrderDetailsPrintViewPath, models, controller),
                Header = new PdfRouteContent("PdfReceiptHeader", "Common", routeValues, actionContext),
                Footer = new PdfRouteContent("PdfReceiptFooter", "Common", routeValues, actionContext)
            };

            return _pdfConverter.Convert(settings);
        }

        /// <summary>
        /// The PDF inline, with its file name, as the Web API 2 version responded.
        /// </summary>
        public IActionResult CreateResult(byte[] pdfData, string fileName, ActionContext actionContext)
        {
            Guard.NotNull(pdfData, nameof(pdfData));

            if (fileName.HasValue())
            {
                var contentDisposition = new ContentDispositionHeaderValue("inline") { FileName = "\"" + PathHelper.SanitizeFileName(fileName) + "\"" };
                actionContext.HttpContext.Response.Headers["Content-Disposition"] = contentDisposition.ToString();
            }

            return new FileContentResult(pdfData, "application/pdf");
        }
    }
}
