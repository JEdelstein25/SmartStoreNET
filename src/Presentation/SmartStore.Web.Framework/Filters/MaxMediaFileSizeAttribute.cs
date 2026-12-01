using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Domain.Media;
using SmartStore.Services.Media;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// Filters a request by the size of uploaded files according to <see cref="MediaSettings.MaxUploadFileSize"/>.
    /// </summary>
    public class MaxMediaFileSizeAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var request = filterContext?.HttpContext?.Request;
            if (request == null || filterContext.IsChildAction() || !request.HasFormContentType || request.Form.Files.Count <= 0)
            {
                return;
            }

            var services = filterContext.HttpContext.RequestServices;
            long maxBytes = 1024 * services.GetRequiredService<MediaSettings>().MaxUploadFileSize;

            foreach (var file in request.Form.Files)
            {
                if (file.Length > maxBytes)
                {
                    throw services.GetRequiredService<MediaExceptionFactory>().MaxFileSizeExceeded(file.FileName, file.Length, maxBytes);
                }
            }
        }
    }
}
