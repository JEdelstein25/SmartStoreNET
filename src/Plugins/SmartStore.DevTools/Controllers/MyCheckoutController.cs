using Microsoft.AspNetCore.Mvc;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.DevTools.Controllers
{
    /// <summary>
    /// The page that <see cref="Filters.SampleCheckoutFilter"/> redirects the checkout to, on the route "SmartStore.DevTools.MyCheckout".
    /// </summary>
    [Area("SmartStore.DevTools")]
    public class MyCheckoutController : PublicControllerBase
    {
        public IActionResult MyBillingAddress()
        {
            return View();
        }
    }
}
