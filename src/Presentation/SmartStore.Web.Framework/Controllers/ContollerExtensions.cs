using System.IO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Common;
using SmartStore.Services.Stores;
using SmartStore.Utilities;

#pragma warning disable 1573

namespace SmartStore.Web.Framework.Controllers
{
    // InvokeAction and RootActionView are gone: ASP.NET Core has no child actions (view components replace them, #157).
    public static class ContollerExtensions
    {
        #region Render view

        /// <summary>
        /// Render partial view to string
        /// </summary>
        /// <returns>Result</returns>
        public static string RenderPartialViewToString(this Controller controller)
        {
            return RenderPartialViewToString(controller, null, null, null);
        }

        /// <summary>
        /// Render partial view to string
        /// </summary>
        /// <param name="controller"></param>
        /// <param name="viewName">View name</param>
        /// <returns>Result</returns>
        public static string RenderPartialViewToString(this Controller controller, string viewName)
        {
            return RenderPartialViewToString(controller, viewName, null, null);
        }

        /// <summary>
        /// Render partial view to string
        /// </summary>
        /// <param name="controller"></param>
        /// <param name="model">Model</param>
        /// <returns>Result</returns>
        public static string RenderPartialViewToString(this Controller controller, object model)
        {
            return RenderPartialViewToString(controller, null, model, null);
        }

        /// <summary>
        /// Render partial view to string
        /// </summary>
        /// <param name="controller"></param>
        /// <param name="viewName">View name</param>
        /// <param name="model">Model</param>
        /// <returns>Result</returns>
        public static string RenderPartialViewToString(this Controller controller, string viewName, object model)
        {
            return RenderPartialViewToString(controller, viewName, model, null);
        }

        /// <summary>
        /// Render partial view to string
        /// </summary>
        /// <param name="controller"></param>
        /// <param name="viewName">View name</param>
        /// <param name="model">Model</param>
        /// <param name="additionalViewData">Additional view data</param>
        /// <returns>Result</returns>
        public static string RenderPartialViewToString(this Controller controller, string viewName, object model, object additionalViewData)
        {
            controller.ViewData.Model = model;

            if (additionalViewData != null)
            {
                controller.ViewData.AddRange(CommonHelper.ObjectToDictionary(additionalViewData));

                if (additionalViewData is ViewDataDictionary vdd)
                {
                    controller.ViewData.TemplateInfo.HtmlFieldPrefix = vdd.TemplateInfo.HtmlFieldPrefix;
                }
            }

            return RenderView(controller, viewName, false);
        }

        /// <summary>
        /// Render view to string
        /// </summary>
        /// <returns>Result</returns>
        public static string RenderViewToString(this Controller controller)
        {
            return RenderViewToString(controller, null, null);
        }

        /// <summary>
        /// Render view to string
        /// </summary>
        /// <param name="model">Model</param>
        /// <returns>Result</returns>
        public static string RenderViewToString(this Controller controller, object model)
        {
            return RenderViewToString(controller, null, model);
        }

        /// <summary>
        /// Render view to string
        /// </summary>
        /// <param name="viewName">View name</param>
        /// <returns>Result</returns>
        public static string RenderViewToString(this Controller controller, string viewName)
        {
            return RenderViewToString(controller, viewName, null);
        }

        /// <summary>
        /// Render view to string. The view sets its layout (ASP.NET Core has no master name).
        /// </summary>
        /// <param name="viewName">View name</param>
        /// <param name="model">Model</param>
        /// <returns>Result</returns>
        public static string RenderViewToString(this Controller controller, string viewName, object model)
        {
            controller.ViewData.Model = model;

            return RenderView(controller, viewName, true);
        }

        private static string RenderView(Controller controller, string viewName, bool isMainPage)
        {
            var context = controller.ControllerContext;

            if (viewName.IsEmpty())
                viewName = context.ActionDescriptor.ActionName;

            var viewEngine = context.HttpContext.RequestServices.GetRequiredService<ICompositeViewEngine>();

            // A path ("~/Views/..." or "Product.cshtml") is found by GetView, a name by FindView.
            var viewResult = viewEngine.GetView(null, viewName, isMainPage);
            if (!viewResult.Success)
            {
                viewResult = viewEngine.FindView(context, viewName, isMainPage);
            }

            // if view not found, throw an exception with searched locations
            if (!viewResult.Success)
            {
                throw new ViewNotFoundException(viewName, viewResult.SearchedLocations);
            }

            using (var sw = new StringWriter())
            {
                var viewContext = new ViewContext(context, viewResult.View, controller.ViewData, controller.TempData, sw, new HtmlHelperOptions());

                // Razor writes the view into the StringWriter; there is no request I/O to block on.
                viewResult.View.RenderAsync(viewContext).GetAwaiter().GetResult();

                return sw.ToString();
            }
        }

        #endregion

        /// <summary>
        /// Get active store scope (for multi-store configuration mode)
        /// </summary>
        /// <param name="controller">Controller</param>
        /// <param name="storeService">Store service</param>
        /// <param name="workContext">Work context</param>
        /// <returns>Store ID; 0 if we are in a shared mode</returns>
        public static int GetActiveStoreScopeConfiguration(this ControllerBase controller, IStoreService storeService, IWorkContext workContext)
        {
            //ensure that we have 2 (or more) stores
            if (storeService.GetAllStores().Count < 2)
                return 0;

            var storeId = workContext.CurrentCustomer.GetAttribute<int>(SystemCustomerAttributeNames.AdminAreaStoreScopeConfiguration);
            var store = storeService.GetStoreById(storeId);
            return store != null ? store.Id : 0;
        }
    }
}
