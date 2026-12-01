using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Core;
using SmartStore.Core.Localization;
using SmartStore.Core.Packaging;
using SmartStore.Core.Themes;
using SmartStore.Services;
using SmartStore.Core.Security;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class PackagingControllerTests
    {
        [Test]
        public void UploadPackage_reports_the_content_files_the_install_skipped()
        {
            var packageManager = new Mock<IPackageManager>();
            packageManager
                .Setup(x => x.Install(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns(new PackageInfo
                {
                    Id = "SmartStore.Plugin.Sample",
                    Type = "Plugin",
                    SkippedFiles = new List<string> { "Content/Web.config.transform", "Content/App_Start/Startup.cs.pp" }
                });

            var permissions = new Mock<IPermissionService>();
            permissions.Setup(x => x.Authorize(It.IsAny<string>())).Returns(true);
            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.Permissions).Returns(permissions.Object);
            services.SetupGet(x => x.WebHelper).Returns(Mock.Of<IWebHelper>());

            var controller = new PackagingController(packageManager.Object, new Lazy<IThemeRegistry>(() => Mock.Of<IThemeRegistry>()))
            {
                Services = services.Object,
                T = (key, args) => new LocalizedString(args?.Length > 0 ? key + ": " + string.Join("|", args) : key),
                ControllerContext = new ControllerContext { HttpContext = CreateUpload("SmartStore.Plugin.Sample.1.0.0.nupkg") }
            };

            var json = JObject.FromObject(((JsonResult)controller.UploadPackage()).Value);

            Assert.That((bool)json["success"], Is.True, (string)json["message"]);
            Assert.That((string)json["message"], Is.EqualTo("Admin.Packaging.InstallSuccess"));
            Assert.That((string)json["warning"],
                Is.EqualTo("Admin.Packaging.SkippedFiles: Content/Web.config.transform, Content/App_Start/Startup.cs.pp"));
        }

        [Test]
        public void UploadPackage_without_skipped_files_has_no_warning()
        {
            var packageManager = new Mock<IPackageManager>();
            packageManager
                .Setup(x => x.Install(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns(new PackageInfo { Id = "SmartStore.Plugin.Sample", Type = "Plugin" });

            var permissions = new Mock<IPermissionService>();
            permissions.Setup(x => x.Authorize(It.IsAny<string>())).Returns(true);
            var services = new Mock<ICommonServices>();
            services.SetupGet(x => x.Permissions).Returns(permissions.Object);
            services.SetupGet(x => x.WebHelper).Returns(Mock.Of<IWebHelper>());

            var controller = new PackagingController(packageManager.Object, new Lazy<IThemeRegistry>(() => Mock.Of<IThemeRegistry>()))
            {
                Services = services.Object,
                ControllerContext = new ControllerContext { HttpContext = CreateUpload("SmartStore.Plugin.Sample.1.0.0.nupkg") }
            };

            var json = JObject.FromObject(((JsonResult)controller.UploadPackage()).Value);

            Assert.That((bool)json["success"], Is.True, (string)json["message"]);
            Assert.That(json["warning"].Type, Is.EqualTo(JTokenType.Null));
        }

        private static HttpContext CreateUpload(string fileName)
        {
            var bytes = new byte[] { 1, 2, 3, 4 };
            var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "packagefile", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/octet-stream"
            };

            var httpContext = new DefaultHttpContext();
            httpContext.Request.ContentType = "multipart/form-data; boundary=x";
            httpContext.Request.Form = new FormCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>(), new FormFileCollection { file });
            return httpContext;
        }
    }
}
