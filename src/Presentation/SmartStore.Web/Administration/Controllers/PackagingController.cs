using System;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Core.Logging;
using SmartStore.Core.Packaging;
using SmartStore.Core.Security;
using SmartStore.Core.Themes;
using SmartStore.Utilities;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;

namespace SmartStore.Admin.Controllers
{
    [AdminAuthorize]
    public class PackagingController : AdminControllerBase
    {
        private readonly IPackageManager _packageManager;
        private readonly Lazy<IThemeRegistry> _themeRegistry;

        public PackagingController(
            IPackageManager packageManager,
            Lazy<IThemeRegistry> themeRegistry)
        {
            _packageManager = packageManager;
            _themeRegistry = themeRegistry;
        }

        // Child action (Plugin and Theme lists).
        [HttpGet]
        public ActionResult UploadPackage(bool isTheme)
        {
            var title = isTheme ? T("Admin.Packaging.UploadTheme").Text : T("Admin.Packaging.UploadPlugin").Text;
            var info = isTheme ? T("Admin.Packaging.Dialog.ThemeInfo").Text : T("Admin.Packaging.Dialog.PluginInfo").Text;

            var model = new { Title = title, Info = info };
            return PartialView(CommonHelper.ToExpando(model));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UploadPackage(string returnUrl = "")
        {
            var isTheme = false;
            var success = false;
            string message = null;
            string warning = null;

            try
            {
                var file = Request.ToPostedFileResult();
                if (file == null)
                {
                    return Json(new { success, message = T("Admin.Common.UploadFile").Text, returnUrl });
                }

                var requiredPermission = (isTheme = PackagingUtils.IsTheme(file.FileName))
                    ? Permissions.Configuration.Theme.Upload
                    : Permissions.Configuration.Plugin.Upload;

                if (!Services.Permissions.Authorize(requiredPermission))
                {
                    message = T("Admin.AccessDenied.Description");
                    return Json(new { success, file.FileName, message });
                }

                if (!file.FileExtension.IsCaseInsensitiveEqual(".nupkg"))
                {
                    return Json(new { success, file.FileName, message = T("Admin.Packaging.NotAPackage").Text, returnUrl });
                }

                var location = CommonHelper.MapPath("~/App_Data");
                var appPath = CommonHelper.MapPath("~/");

                if (isTheme)
                {
                    // Avoid getting terrorized by IO events.
                    _themeRegistry.Value.StopMonitoring();
                }

                var packageInfo = _packageManager.Install(file.Stream, location, appPath);

                // Content files NuGet 2 would have transformed are skipped (#175). Show them instead of only logging them.
                if (packageInfo?.SkippedFiles?.Count > 0)
                {
                    var files = string.Join(", ", packageInfo.SkippedFiles);
                    warning = T("Admin.Packaging.SkippedFiles", files).Text;
                    if (warning.IsCaseInsensitiveEqual("Admin.Packaging.SkippedFiles"))
                    {
                        // New resources reach a database only on a fresh install, so existing shops don't have this one.
                        warning = "The following package files were skipped because transform files (.transform, .pp, .xdt) are not supported: " + files;
                    }
                }

                if (isTheme)
                {
                    // Create manifest.
                    if (packageInfo != null)
                    {
                        var manifest = ThemeManifest.Create(packageInfo.ExtensionDescriptor.Path);
                        if (manifest != null)
                        {
                            _themeRegistry.Value.AddThemeManifest(manifest);
                        }
                    }

                    // SOFT start IO events again.
                    _themeRegistry.Value.StartMonitoring(false);
                }

                if (!isTheme)
                {
                    message = T("Admin.Packaging.InstallSuccess").Text;
                    // Stops the host through IHostApplicationLifetime; the host process manager starts it again.
                    Services.WebHelper.RestartAppDomain();
                }
                else
                {
                    message = T("Admin.Packaging.InstallSuccess.Theme").Text;
                }

                success = true;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                Logger.Error(ex);
            }

            return Json(new { success, message, warning, returnUrl });
        }
    }
}
