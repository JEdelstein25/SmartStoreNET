using Microsoft.AspNetCore.Mvc;

namespace SmartStore.Web.Framework.Modelling
{
    /// <summary>
    /// Redirects while keeping TempData (MVC 5 used it to redirect from within child actions).
    /// </summary>
    public class PermissiveRedirectResult : RedirectResult
    {
        public PermissiveRedirectResult(string url)
            : base(url)
        {
        }

        public override void ExecuteResult(ActionContext context)
        {
            KeepTempData(context);
            base.ExecuteResult(context);
        }

        public override System.Threading.Tasks.Task ExecuteResultAsync(ActionContext context)
        {
            KeepTempData(context);
            return base.ExecuteResultAsync(context);
        }

        private static void KeepTempData(ActionContext context)
        {
            var factory = (Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionaryFactory)context.HttpContext.RequestServices
                .GetService(typeof(Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionaryFactory));
            factory?.GetTempData(context.HttpContext).Keep();
        }
    }
}
