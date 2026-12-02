using Microsoft.AspNetCore.Mvc;
using SmartStore.ComponentModel;
using SmartStore.Core.Security;
using SmartStore.DevTools.Models;
using SmartStore.DevTools.Security;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Settings;
using StackExchange.Profiling;

namespace SmartStore.DevTools.Controllers
{
    [Area("SmartStore.DevTools")]
    public partial class DevToolsController : SmartController
    {
        [AdminAuthorize, Permission(DevToolsPermissions.Read)]
        [LoadSetting]
        public IActionResult Configure(ProfilerSettings settings)
        {
            var model = MiniMapper.Map<ProfilerSettings, ConfigurationModel>(settings);

            return View(model);
        }

        [AdminAuthorize, Permission(DevToolsPermissions.Update)]
        [HttpPost, SaveSetting]
        [ValidateAntiForgeryToken]
        public IActionResult Configure(ConfigurationModel model, ProfilerSettings settings)
        {
            if (!ModelState.IsValid)
            {
                return Configure(settings);
            }

            ModelState.Clear();
            MiniMapper.Map(model, settings);

            return RedirectToConfiguration("SmartStore.DevTools");
        }

        /// <summary>
        /// The profiler's includes in the head of a page, registered by <see cref="Filters.ProfilerFilter"/>.
        /// Empty unless the middleware profiles the request and its user may see the results.
        /// </summary>
        public IActionResult MiniProfiler()
        {
            if (!ControllerContext.IsChildAction() || ControllerContext.GetParentViewContext().IsBareBonePage())
            {
                return new EmptyResult();
            }

            var includes = StackExchange.Profiling.MiniProfiler.Current?.RenderIncludes(HttpContext, showControls: true);
            return Content(includes?.ToString() ?? string.Empty, "text/html");
        }
    }
}
