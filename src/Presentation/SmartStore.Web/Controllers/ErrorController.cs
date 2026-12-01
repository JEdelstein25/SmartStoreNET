using Microsoft.AspNetCore.Mvc;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Infrastructure;

namespace SmartStore.Web.Controllers
{
    public class ErrorController : SmartController
    {
        [MapLegacyRoutes]
        public new ActionResult NotFound()
        {
            return base.NotFound();
        }

        public ActionResult Index()
        {
            this.Response.StatusCode = 500;

            return View("Error");
        }

        //public ActionResult DoThrow()
        //{
        //	throw Error.Application("This error was thrown on purpose for testing reasons.");
        //}

    }
}