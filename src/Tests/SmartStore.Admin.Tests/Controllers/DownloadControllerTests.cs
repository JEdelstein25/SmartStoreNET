using System.Collections.Generic;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Localization;
using SmartStore.Services.Media;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class DownloadControllerTests
    {
        [Test]
        public void Uploading_a_file_stores_it_and_returns_its_download_id()
        {
            var uploaded = new byte[] { 37, 80, 68, 70, 45, 49 };
            byte[] stored = null;
            string storedPath = null;

            var mediaService = new Mock<IMediaService>();
            mediaService.Setup(x => x.CombinePaths(It.IsAny<string[]>())).Returns((string[] parts) => string.Join("/", parts));
            mediaService
                .Setup(x => x.SaveFile(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<bool>(), It.IsAny<DuplicateFileHandling>()))
                .Returns((string path, Stream stream, bool isTransient, DuplicateFileHandling dupe) =>
                {
                    storedPath = path;
                    using var copy = new MemoryStream();
                    stream.CopyTo(copy);
                    stored = copy.ToArray();
                    return new MediaFileInfo(new MediaFile { Id = 512, Name = "manual.pdf", MediaType = "document" }, null, null, "downloads");
                });

            Download inserted = null;
            var downloadService = new Mock<IDownloadService>();
            downloadService
                .Setup(x => x.InsertDownload(It.IsAny<Download>()))
                .Callback((Download d) =>
                {
                    d.Id = 77;
                    inserted = d;
                });

            var controller = new DownloadController(downloadService.Object, mediaService.Object, new MediaSettings())
            {
                T = (key, args) => new LocalizedString(key),
                ControllerContext = new ControllerContext { HttpContext = CreateUpload("manual.pdf", uploaded) }
            };

            // The download editor first uploads the file into the Downloads album...
            var upload = JObject.FromObject(((JsonResult)controller.AsyncUpload("ctrl-1", entityId: 9, entityName: "Product")).Value);

            Assert.That((bool)upload["success"], Is.True);
            Assert.That((int)upload["id"], Is.EqualTo(512));
            Assert.That(storedPath, Is.EqualTo(SystemAlbumProvider.Downloads + "/manual.pdf"));
            Assert.That(stored, Is.EqualTo(uploaded));

            // ...then turns the stored media file into a download, whose id it keeps.
            var created = JObject.FromObject(((JsonResult)controller.CreateDownloadFromMediaFile((int)upload["id"], 9, "Product")).Value);

            Assert.That((bool)created["success"], Is.True);
            Assert.That((int)created["downloadId"], Is.EqualTo(77));
            Assert.That(inserted.MediaFileId, Is.EqualTo(512));
            Assert.That(inserted.EntityId, Is.EqualTo(9));
            Assert.That(inserted.EntityName, Is.EqualTo("Product"));
            Assert.That(inserted.UseDownloadUrl, Is.False);
            Assert.That(inserted.IsTransient, Is.True);
        }

        private static HttpContext CreateUpload(string fileName, byte[] bytes)
        {
            var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/pdf"
            };

            var httpContext = new DefaultHttpContext();
            httpContext.Request.ContentType = "multipart/form-data; boundary=x";
            httpContext.Request.Form = new FormCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>(), new FormFileCollection { file });
            return httpContext;
        }
    }
}
