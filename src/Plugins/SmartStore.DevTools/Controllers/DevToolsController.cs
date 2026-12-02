using Microsoft.AspNetCore.Mvc;
using SmartStore.ComponentModel;
using SmartStore.Core.Security;
using SmartStore.DevTools.Models;
using SmartStore.DevTools.Security;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Settings;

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
    }
}
