using Microsoft.AspNetCore.Mvc;

// use base SmartStore Namespace to ensure the extension methods are always available
namespace SmartStore
{
    public static class ActionResultExtensions
    {
        public static bool IsHtmlViewResult(this IActionResult result)
        {
            if (result is ViewResult || result is PartialViewResult)
                return true;

            var contentResult = result as ContentResult;
            if (contentResult != null)
            {
                return contentResult.ContentType.IsCaseInsensitiveEqual("text/html");
            }

            return false;
        }
    }
}
