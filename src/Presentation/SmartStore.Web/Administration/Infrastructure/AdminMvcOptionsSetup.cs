using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.Options;
using SmartStore.Core.Data;

namespace SmartStore.Admin.Infrastructure
{
    /// <summary>
    /// Registers the admin's MVC conventions and global filters when the host configures MVC.
    /// </summary>
    public class AdminMvcOptionsSetup : IConfigureOptions<MvcOptions>
    {
        public void Configure(MvcOptions options)
        {
            options.Conventions.Add(new AdminAreaConvention());

            if (DataSettings.DatabaseIsInstalled())
            {
                // Theme and store preview on every non-admin page (MVC 5 registered it for PublicControllerBase only).
                options.Filters.Add(new ServiceFilterAttribute(typeof(PreviewModeFilter)));
            }
        }
    }

    /// <summary>
    /// Puts the controllers of the <c>SmartStore.Admin.Controllers</c> namespace in the Admin area, as the
    /// namespace constraint of the MVC 5 admin route did, so they need no <see cref="AreaAttribute"/> each.
    /// </summary>
    public class AdminAreaConvention : IApplicationModelConvention
    {
        public const string AreaName = "Admin";
        public const string ControllerNamespace = "SmartStore.Admin.Controllers";

        public void Apply(ApplicationModel application)
        {
            foreach (var controller in application.Controllers)
            {
                Apply(controller);
            }
        }

        private static void Apply(ControllerModel controller)
        {
            if (controller.RouteValues.ContainsKey("area"))
            {
                return;
            }

            var ns = controller.ControllerType.Namespace;
            if (ns != null && (ns == ControllerNamespace || ns.StartsWith(ControllerNamespace + ".", StringComparison.Ordinal)))
            {
                controller.RouteValues["area"] = AreaName;
            }
        }
    }
}
