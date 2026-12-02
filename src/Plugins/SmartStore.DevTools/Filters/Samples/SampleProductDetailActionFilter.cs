using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Services;
using SmartStore.Web.Models.Catalog;

namespace SmartStore.DevTools.Filters
{
    public class SampleProductDetailActionFilter : IActionFilter
    {
        private readonly ICommonServices _services;

        public SampleProductDetailActionFilter(ICommonServices services)
        {
            _services = services;
        }

        public void OnActionExecuting(ActionExecutingContext filterContext)
        {
        }

        public void OnActionExecuted(ActionExecutedContext filterContext)
        {
            var result = filterContext.Result as ViewResult;
            if (result == null)
            {
                // The controller action didn't return a view result 
                // => no need to continue any further
                return;
            }

            var model = result.Model as ProductDetailsModel;
            if (model == null)
            {
                // there's no model or the model was not of the expected type 
                // => no need to continue any further
                return;
            }

            // modify some property value
            model.ActionItems["dev"] = new ProductDetailsModel.ActionItemModel
            {
                Key = "dev",
                Title = _services.Localization.GetResource("Dev"),
                Tooltip = _services.Localization.GetResource("Dev.Hint"),
                CssClass = "action-dev x-ajax-cart-link",
                IconCssClass = "icm icm-code",
                // Link to an action of your plugin with the controller's URL helper:
                //Href = ((Controller)filterContext.Controller).Url.Action("MyOwnAction", "MyPlugin", new { id = model.Id, area = "MyPlugin" })
                Href = "https://www.smartstore.com"
            };
        }
    }
}
