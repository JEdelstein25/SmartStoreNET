using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using SmartStore.Core;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Services.Catalog;
using SmartStore.Services.Configuration;
using SmartStore.Services.Customers;
using SmartStore.Services.Orders;
using SmartStore.Web.Framework;

namespace SmartStore.GoogleAnalytics.Components
{
    /// <summary>
    /// Renders the Analytics tracking script, or the ecommerce script on the checkout completed page.
    /// Replaces the PublicInfo child action, which <see cref="Controllers.WidgetsGoogleAnalyticsController.PublicInfo"/> now forwards to.
    /// </summary>
    public class GoogleAnalyticsViewComponent : ViewComponent
    {
        private readonly IWorkContext _workContext;
        private readonly IStoreContext _storeContext;
        private readonly ISettingService _settingService;
        private readonly IOrderService _orderService;
        private readonly ICategoryService _categoryService;
        private readonly ICookieManager _cookieManager;
        private readonly ILogger _logger;
        private readonly Localizer _localizer;

        public GoogleAnalyticsViewComponent(
            IWorkContext workContext,
            IStoreContext storeContext,
            ISettingService settingService,
            IOrderService orderService,
            ICategoryService categoryService,
            ICookieManager cookieManager,
            ILogger logger,
            Localizer localizer)
        {
            _workContext = workContext;
            _storeContext = storeContext;
            _settingService = settingService;
            _orderService = orderService;
            _categoryService = categoryService;
            _cookieManager = cookieManager;
            _logger = logger;
            _localizer = localizer;
        }

        public IViewComponentResult Invoke(string widgetZone)
        {
            string globalScript = "";
            // The page's own route: the request's route values, not those of the child action that runs this component.
            var routeValues = HttpContext.Request.RouteValues;

            try
            {
                var cookiesAllowed = _cookieManager.IsCookieAllowed(new ControllerContext { HttpContext = HttpContext }, CookieType.Analytics);

                // Special case, if we are in last step of checkout, we can use order total for conversion value
                if (string.Equals(routeValues["controller"]?.ToString(), "checkout", StringComparison.InvariantCultureIgnoreCase) &&
                    string.Equals(routeValues["action"]?.ToString(), "completed", StringComparison.InvariantCultureIgnoreCase))
                {
                    var lastOrder = GetLastOrder();
                    globalScript += GetEcommerceScript(lastOrder, cookiesAllowed);
                }
                else
                {
                    globalScript += GetTrackingScript(cookiesAllowed);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error creating scripts for google ecommerce tracking");
            }

            return new HtmlContentViewComponentResult(new HtmlString(globalScript));
        }

        private Order GetLastOrder()
        {
            var order = _orderService.SearchOrders(_storeContext.CurrentStore.Id, _workContext.CurrentCustomer.Id,
                null, null, null, null, null, null, null, null, 0, 1).FirstOrDefault();
            return order;
        }

        private string GetOptOutCookieScript()
        {
            var settings = _settingService.LoadSetting<GoogleAnalyticsSettings>(_storeContext.CurrentStore.Id);
            var script = @"
				var gaProperty = '{GOOGLEID}'; 
				var disableStr = 'ga-disable-' + gaProperty; 
				if (document.cookie.indexOf(disableStr + '=true') > -1) { 
					window[disableStr] = true;
				} 
				function gaOptout() { 
					document.cookie = disableStr + '=true; expires=Thu, 31 Dec 2099 23:59:59 UTC; path=/'; 
					window[disableStr] = true; 
					alert('{NOTIFICATION}'); 
				} 
			";

            script = script + "\n";
            script = script.Replace("{GOOGLEID}", settings.GoogleId);
            script = script.Replace("{NOTIFICATION}", _localizer("Plugins.Widgets.GoogleAnalytics.OptOutNotification").JsText.ToHtmlString());

            return script;
        }

        private string GetStorageScript()
        {
            // If no consent to analytical cookies was given, set storage to none.
            var script = @"
                {
                  'storage': 'none',
                  'clientId': '" + _workContext.CurrentCustomer.CustomerGuid + @"',
                  'storeGac': false
                }
			";

            script = script + "\n";
            
            return script;
        }

        private string GetTrackingScript(bool cookiesAllowed)
        {
            var settings = _settingService.LoadSetting<GoogleAnalyticsSettings>(_storeContext.CurrentStore.Id);
            var script = settings.TrackingScript + "\n";
            script = script.Replace("{GOOGLEID}", settings.GoogleId);
            script = script.Replace("{ECOMMERCE}", "");
            script = script.Replace("{OPTOUTCOOKIE}", GetOptOutCookieScript());
            script = script.Replace("{STORAGETYPE}", cookiesAllowed ? "'auto'" : GetStorageScript());

            return script;
        }

        private string GetEcommerceScript(Order order, bool cookiesAllowed)
        {
            var settings = _settingService.LoadSetting<GoogleAnalyticsSettings>(_storeContext.CurrentStore.Id);

            var script = settings.TrackingScript + "\n";
            script = script.Replace("{GOOGLEID}", settings.GoogleId);
            script = script.Replace("{OPTOUTCOOKIE}", GetOptOutCookieScript());

            if (order != null)
            {
                var site = _storeContext.CurrentStore.Url
                    .EmptyNull()
                    .Replace("http://", "")
                    .Replace("https://", "")
                    .Replace("/", "");

                var ecScript = settings.EcommerceScript + "\n";
                ecScript = ecScript.Replace("{GOOGLEID}", settings.GoogleId);
                ecScript = ecScript.Replace("{ORDERID}", order.GetOrderNumber());
                ecScript = ecScript.Replace("{SITE}", FixIllegalJavaScriptChars(site));
                ecScript = ecScript.Replace("{TOTAL}", order.OrderTotal.ToString("0.00", CultureInfo.InvariantCulture));
                ecScript = ecScript.Replace("{TAX}", order.OrderTax.ToString("0.00", CultureInfo.InvariantCulture));
                ecScript = ecScript.Replace("{SHIP}", order.OrderShippingInclTax.ToString("0.00", CultureInfo.InvariantCulture));
                ecScript = ecScript.Replace("{CITY}", order.BillingAddress == null ? "" : FixIllegalJavaScriptChars(order.BillingAddress.City));
                ecScript = ecScript.Replace("{STATEPROVINCE}", order.BillingAddress == null || order.BillingAddress.StateProvince == null
                    ? ""
                    : FixIllegalJavaScriptChars(order.BillingAddress.StateProvince.Name));
                ecScript = ecScript.Replace("{COUNTRY}", order.BillingAddress == null || order.BillingAddress.Country == null
                    ? ""
                    : FixIllegalJavaScriptChars(order.BillingAddress.Country.Name));
                ecScript = ecScript.Replace("{CURRENCY}", order.CustomerCurrencyCode);

                var sb = new StringBuilder();
                if (settings.EcommerceDetailScript.HasValue())
                {
                    foreach (var item in order.OrderItems)
                    {
                        var ecDetailScript = settings.EcommerceDetailScript;
                        var defaultProductCategory = _categoryService.GetProductCategoriesByProductId(item.ProductId).FirstOrDefault();
                        var categoryName = defaultProductCategory != null
                            ? defaultProductCategory.Category.Name
                            : "";

                        // The SKU code is a required parameter for every item that is added to the transaction.
                        item.Product.MergeWithCombination(item.AttributesXml);

                        ecDetailScript = ecDetailScript.Replace("{ORDERID}", order.GetOrderNumber());
                        ecDetailScript = ecDetailScript.Replace("{PRODUCTSKU}", FixIllegalJavaScriptChars(item.Product.Sku));
                        ecDetailScript = ecDetailScript.Replace("{PRODUCTNAME}", FixIllegalJavaScriptChars(item.Product.Name));
                        ecDetailScript = ecDetailScript.Replace("{CATEGORYNAME}", FixIllegalJavaScriptChars(categoryName));
                        ecDetailScript = ecDetailScript.Replace("{UNITPRICE}", item.UnitPriceInclTax.ToString("0.00", CultureInfo.InvariantCulture));
                        ecDetailScript = ecDetailScript.Replace("{QUANTITY}", item.Quantity.ToString());

                        sb.AppendLine(ecDetailScript);
                    }
                }

                ecScript = ecScript.Replace("{DETAILS}", sb.ToString());
                script = script.Replace("{ECOMMERCE}", ecScript);

                // If no consent to third party cookies was given, set storage to none.
                script = script.Replace("{STORAGETYPE}", cookiesAllowed ? "'auto'" : GetStorageScript());
            }

            return script;
        }

        private string FixIllegalJavaScriptChars(string text)
        {
            if (!text.HasValue())
                return text;

            //replace ' with \' (http://stackoverflow.com/questions/4292761/need-to-url-encode-labels-when-tracking-events-with-google-analytics)
            text = text.Replace("'", "\\'");
            return text;
        }
    }
}
