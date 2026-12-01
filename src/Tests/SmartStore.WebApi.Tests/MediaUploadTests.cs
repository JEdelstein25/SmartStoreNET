using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Collections;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Security;
using SmartStore.Data;
using SmartStore.Services.Catalog;
using SmartStore.Services.Customers;
using SmartStore.Services.DataExchange.Import;
using SmartStore.Services.Media;
using SmartStore.Services.Media.Imaging;
using SmartStore.Services.Stores;
using SmartStore.Services.Tasks;
using SmartStore.Web.Framework.WebApi.Caching;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;
using Client = SmartStore.WebApi.Client;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The media, download and upload endpoints on a test host built like the store's (see <see cref="WebApiHostingTests"/>),
    /// with requests that SmartStore.WebApi.Client signs and encodes, multipart bodies included.
    /// Services are mocks; the database context is EF Core's in-memory provider.
    /// </summary>
    [TestFixture]
    public class MediaUploadTests
    {
        private const string PublicKey = "0123456789abcdef0123456789abcdef";
        private const string SecretKey = "fedcba9876543210fedcba9876543210";
        private const int ProductId = 7;
        private const int CatalogAlbumId = 3;
        private const int ExistingPictureId = 55;

        private int _nextFileId;
        private ImportProfile _importProfile;
        private IHost _host;
        private HttpClient _client;
        private string _tempDir;
        private Product _product;
        private readonly List<(string Path, byte[] Data, bool IsTransient, DuplicateFileHandling Handling)> _savedFiles = new();
        private readonly List<ProductMediaFile> _insertedPictures = new();
        private readonly List<string> _authorizedPermissions = new();

        [OneTimeSetUp]
        public async Task StartHost()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "webapi-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);

            var customer = new Customer { Id = 5, Username = "api-user", Active = true };
            var customerService = new Mock<ICustomerService>();
            customerService.Setup(x => x.GetCustomerById(5)).Returns(customer);

            var permissionService = new Mock<IPermissionService>();
            permissionService
                .Setup(x => x.Authorize(It.IsAny<string>(), It.IsAny<Customer>()))
                .Returns((string permission, Customer _) =>
                {
                    lock (_authorizedPermissions) _authorizedPermissions.Add(permission);
                    return true;
                });

            _product = new Product { Id = ProductId, Name = "Shoe", Sku = "SKU-7" };
            var productService = new Mock<IProductService>();
            productService.Setup(x => x.GetProductById(ProductId)).Returns(_product);
            productService.Setup(x => x.GetProductBySku("SKU-7")).Returns(_product);
            productService
                .Setup(x => x.InsertProductPicture(It.IsAny<ProductMediaFile>()))
                .Callback((ProductMediaFile x) => _insertedPictures.Add(x));

            var mediaService = CreateMediaService();

            var folderService = new Mock<IFolderService>();
            folderService
                .Setup(x => x.GetNodeByPath(SystemAlbumProvider.Catalog))
                .Returns(new TreeNode<MediaFolderNode>(new MediaFolderNode { Id = CatalogAlbumId, Name = "catalog", Path = "catalog" }));

            var root = new TreeNode<MediaFolderNode>(new MediaFolderNode { Id = 0, Name = "Root", Path = "" });
            root.Append(new MediaFolderNode { Id = CatalogAlbumId, Name = "catalog", Path = "catalog", IsAlbum = true });
            folderService.Setup(x => x.GetRootNode()).Returns(root);

            var storeService = new Mock<IStoreService>();
            storeService.Setup(x => x.GetHost(It.IsAny<Store>(), It.IsAny<bool?>())).Returns("http://store.example.com/");
            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(new Store { Id = 1 });
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.CurrentCustomer).Returns(customer);

            var importProfileService = new Mock<IImportProfileService>();
            _importProfile = new ImportProfile { Id = 4, Name = "Products", FolderName = "products-" + Guid.NewGuid().ToString("N"), FileType = ImportFileType.CSV };
            importProfileService.Setup(x => x.GetImportProfileByName("Products")).Returns(_importProfile);

            var mediaFiles = Enumerable.Range(1, 5).Select(i => new MediaFile { Id = i, Name = $"file-{i}.jpg", MimeType = "image/jpeg", MediaType = "image" }).ToList();
            var mediaFileRepository = new Mock<IRepository<MediaFile>>();
            mediaFileRepository.SetupGet(x => x.Table).Returns(mediaFiles.AsQueryable());

            var dbOptions = new DbContextOptionsBuilder<SmartObjectContext>().UseInMemoryDatabase("webapi-media-" + Guid.NewGuid()).Options;

            var pluginAssembly = typeof(WebApiConfigurationProvider).Assembly;
            var typeFinder = new Mock<ITypeFinder>();
            typeFinder.Setup(x => x.GetAssemblies(It.IsAny<bool>())).Returns(new[] { pluginAssembly });
            typeFinder
                .Setup(x => x.FindClassesOfType(typeof(IWebApiConfigurationProvider), It.IsAny<IEnumerable<Assembly>>(), It.IsAny<bool>()))
                .Returns(new[] { typeof(WebApiConfigurationProvider) });

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(container =>
            {
                container.RegisterInstance(typeFinder.Object).As<ITypeFinder>();
                new DependencyRegistrar().Register(container, typeFinder.Object, true);

                // As Web.Framework's DependencyRegistrar: controllers come from the container.
                container.RegisterAssemblyTypes(pluginAssembly).AssignableTo<ControllerBase>().InstancePerDependency();
                container.RegisterType<ServiceBasedControllerActivator>().As<IControllerActivator>().SingleInstance();
            });

            var services = builder.Services;
            services.AddMemoryCache();
            services.AddSingleton<WebApiCachingControllingData>();
            services.AddSingleton<WebApiCachingUserData>();
            services.AddSingleton(customerService.Object);
            services.AddSingleton(permissionService.Object);
            services.AddSingleton(productService.Object);
            services.AddSingleton(mediaService.Object);
            services.AddSingleton(folderService.Object);
            services.AddSingleton(storeService.Object);
            services.AddSingleton(storeContext.Object);
            services.AddSingleton(workContext.Object);
            services.AddSingleton(importProfileService.Object);
            services.AddSingleton(new Mock<ITaskScheduler>().Object);
            services.AddSingleton(new MediaSettings());
            services.AddSingleton(mediaFileRepository.Object);
            services.AddScoped<IDbContext>(_ => new SmartObjectContext(dbOptions));
            services.AddSmartStoreWebApiAuthentication();
            services.AddControllersWithViews().AddApplicationPart(pluginAssembly);

            var app = builder.Build();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllerRoute("Default", "{controller}/{action}/{id?}");

            await app.StartAsync();
            _host = app;
            _client = _host.GetTestClient();

            var cache = _host.Services.GetRequiredService<IMemoryCache>();
            cache.Set(WebApiCachingControllingData.Key, new WebApiControllingCacheData { ValidMinutePeriod = 15, PluginVersion = "1.0", MaxTop = 120, MaxExpansionDepth = 8 });
            cache.Set(WebApiCachingUserData.Key, new List<WebApiUserCacheData>
            {
                new WebApiUserCacheData { GenericAttributeId = 1, CustomerId = 5, Enabled = true, PublicKey = PublicKey, SecretKey = SecretKey }
            });
        }

        private Mock<IMediaService> CreateMediaService()
        {
            var urlGenerator = new Mock<IMediaUrlGenerator>();
            urlGenerator
                .Setup(x => x.GenerateUrl(It.IsAny<MediaFileInfo>(), It.IsAny<ProcessImageQuery>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((MediaFileInfo file, ProcessImageQuery _, string host, bool _) => $"{host}media/{file.Id}/{file.Name}");
            var mediaService = new Mock<IMediaService>();

            mediaService.Setup(x => x.CombinePaths(It.IsAny<string[]>())).Returns((string[] paths) => string.Join("/", paths));
            mediaService
                .Setup(x => x.SearchFiles(It.IsAny<MediaSearchQuery>(), It.IsAny<Func<IQueryable<MediaFile>, IQueryable<MediaFile>>>(), It.IsAny<MediaLoadFlags>()))
                .Returns(new MediaSearchResult(new PagedList<MediaFile>(new List<MediaFile>(), 0, 10), x => null));

            MediaFile equalFile = null;
            mediaService
                .Setup(x => x.FindEqualFile(It.IsAny<Stream>(), It.IsAny<IEnumerable<MediaFile>>(), It.IsAny<bool>(), out equalFile))
                .Returns(false);

            mediaService
                .Setup(x => x.SaveFileAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<bool>(), It.IsAny<DuplicateFileHandling>()))
                .Returns((string path, Stream stream, bool isTransient, DuplicateFileHandling handling) =>
                {
                    using var ms = new MemoryStream();
                    stream.CopyTo(ms);
                    lock (_savedFiles) _savedFiles.Add((path, ms.ToArray(), isTransient, handling));

                    // Overwriting keeps the file's ID, as MediaService does.
                    var id = handling == DuplicateFileHandling.Overwrite ? ExistingPictureId : ++_nextFileId;
                    var file = new MediaFile { Id = id, Name = path.Substring(path.LastIndexOf('/') + 1), MimeType = "image/png", MediaType = "image", Extension = "png" };
                    return Task.FromResult(new MediaFileInfo(file, null, urlGenerator.Object, path.Substring(0, Math.Max(0, path.LastIndexOf('/')))));
                });

            mediaService.Setup(x => x.ConvertMediaFile(It.IsAny<MediaFile>())).Returns((MediaFile x) => new MediaFileInfo(x, null, urlGenerator.Object, "catalog"));
            mediaService
                .Setup(x => x.GetUrl(It.IsAny<MediaFileInfo>(), It.IsAny<ProcessImageQuery>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((MediaFileInfo file, ProcessImageQuery query, string host, bool _) => $"{host}media/{file.Id}/{file.Name}?size={query?.MaxSize ?? 0}");

            return mediaService;
        }

        [OneTimeTearDown]
        public async Task StopHost()
        {
            _client.Dispose();
            await _host.StopAsync();
            _host.Dispose();
            Directory.Delete(_tempDir, true);

            // The import folder is under GlobalSetup's temporary content root; delete it with the fixture.
            var importFolder = _importProfile.GetImportFolder();
            if (Directory.Exists(importFolder))
            {
                Directory.Delete(importFolder, true);
            }
        }

        [SetUp]
        public void Reset()
        {
            _nextFileId = 100;
            _savedFiles.Clear();
            _insertedPictures.Clear();
            _authorizedPermissions.Clear();
            _product.ProductPictures.Clear();
        }

        /// <summary>
        /// Builds the request as the client's main form does: CreateMultipartData, then StartRequest, which encodes and signs it.
        /// </summary>
        private async Task<(HttpStatusCode Status, string Body, HttpResponseMessage Response)> SendWithClient(
            string method, string pathAndQuery, Client.Models.FileUploadModel upload = null, string content = null)
        {
            var consumer = new Client.ApiConsumer();
            var context = new Client.WebApiRequestContext
            {
                PublicKey = PublicKey,
                SecretKey = SecretKey,
                Url = "http://localhost" + pathAndQuery,
                HttpMethod = method,
                HttpAcceptType = Client.ApiConsumer.JsonAcceptType
            };

            var multipartData = upload != null ? consumer.CreateMultipartData(upload) : null;
            var request = consumer.StartRequest(context, content, multipartData, out _);
            Assert.That(request, Is.Not.Null, "The client refused the request context.");

            var response = await _client.SendAsync(request);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(), response);
        }

        private string WriteFile(string name, byte[] data)
        {
            var path = Path.Combine(_tempDir, name);
            File.WriteAllBytes(path, data);
            return path;
        }

        [Test]
        public async Task Uploading_two_product_images_saves_and_attaches_both()
        {
            var image1 = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };
            var image2 = new byte[] { 0x89, 0x50, 0x4E, 0x47, 9, 8, 7, 6 };
            var upload = new Client.Models.FileUploadModel { Id = ProductId };
            upload.Files.Add(new Client.Models.FileUploadModel.FileModel { LocalPath = WriteFile("front.png", image1) });
            upload.Files.Add(new Client.Models.FileUploadModel.FileModel { LocalPath = WriteFile("back.png", image2) });

            var (status, body, _) = await SendWithClient("POST", "/api/v1/Uploads/ProductImages", upload);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(_authorizedPermissions, Does.Contain(Permissions.Catalog.Product.EditPicture));

            // Each file part reached the media service intact, in the catalog album.
            Assert.That(_savedFiles.Select(x => x.Path), Is.EqualTo(new[] { "catalog/front.png", "catalog/back.png" }));
            Assert.That(_savedFiles[0].Data, Is.EqualTo(image1));
            Assert.That(_savedFiles[1].Data, Is.EqualTo(image2));
            Assert.That(_savedFiles.All(x => !x.IsTransient && x.Handling == DuplicateFileHandling.Rename));

            // Both are attached to the product, after its existing pictures.
            Assert.That(_insertedPictures.Select(x => (x.ProductId, x.MediaFileId, x.DisplayOrder)),
                Is.EqualTo(new[] { (ProductId, 101, 1), (ProductId, 102, 2) }));

            // The response keeps the old shape: one UploadImage per file part.
            // [WebApiQueryable] orders the list by its properties, as Web API 2's EnableQuery did, so it is not in upload order.
            var images = JArray.Parse(body).ToDictionary(x => (string)x["FileName"]);
            Assert.That(images.Keys, Is.EquivalentTo(new[] { "front.png", "back.png" }), body);

            var front = images["front.png"];
            Assert.That((string)front["Name"], Is.EqualTo("my-file-1"));
            Assert.That((string)front["FileExtension"], Is.EqualTo(".png"));
            Assert.That((string)front["MediaType"], Is.EqualTo("image/png"));
            Assert.That(((bool)front["Inserted"], (bool)front["Exists"]), Is.EqualTo((true, false)));
            Assert.That((int)front["PictureId"], Is.EqualTo(101));

            var back = images["back.png"];
            Assert.That((int)back["PictureId"], Is.EqualTo(102));
            Assert.That((int)back["Picture"]["Id"], Is.EqualTo(102));
            Assert.That((string)back["FullSizeImageUrl"], Is.EqualTo("http://store.example.com/media/102/back.png?size=0"));
        }

        [Test]
        public async Task Product_image_with_PictureId_overwrites_the_existing_picture()
        {
            var existing = new MediaFile { Id = ExistingPictureId, Name = "old.png", MimeType = "image/png", MediaType = "image", Extension = "png" };
            _product.ProductPictures.Add(new ProductMediaFile { ProductId = ProductId, MediaFileId = ExistingPictureId, MediaFile = existing, DisplayOrder = 4 });

            // Identified by SKU, a custom property of the client's upload model.
            var upload = new Client.Models.FileUploadModel { CustomProperties = { ["Sku"] = "SKU-7" } };
            upload.Files.Add(new Client.Models.FileUploadModel.FileModel { Id = ExistingPictureId, LocalPath = WriteFile("new.png", new byte[] { 1, 2 }) });

            var (status, body, _) = await SendWithClient("POST", "/api/v1/Uploads/ProductImages", upload);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(_savedFiles.Select(x => (x.Path, x.Handling)), Is.EqualTo(new[] { ("catalog/old.png", DuplicateFileHandling.Overwrite) }));
            Assert.That(_insertedPictures, Is.Empty);

            var image = JArray.Parse(body).Single();
            Assert.That(((int)image["PictureId"], (bool)image["Exists"], (bool)image["Inserted"]), Is.EqualTo((ExistingPictureId, true, false)));
        }

        [Test]
        public async Task Unknown_product_is_not_found()
        {
            var upload = new Client.Models.FileUploadModel { Id = 999 };
            upload.Files.Add(new Client.Models.FileUploadModel.FileModel { LocalPath = WriteFile("x.png", new byte[] { 1 }) });

            var (status, body, _) = await SendWithClient("POST", "/api/v1/Uploads/ProductImages", upload);

            Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound), body);
            Assert.That(_savedFiles, Is.Empty);
        }

        [Test]
        public async Task Upload_without_multipart_body_is_unsupported()
        {
            var (status, body, _) = await SendWithClient("POST", "/api/v1/Uploads/ProductImages", content: "{\"Id\":7}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.UnsupportedMediaType), body);
        }

        [Test]
        public async Task Import_files_are_unzipped_into_the_profile_folder()
        {
            var zipPath = Path.Combine(_tempDir, "import.zip");
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                using (var writer = new StreamWriter(zip.CreateEntry("products.csv").Open())) writer.Write("Sku;Name\nS-1;Shoe");
                using (var writer = new StreamWriter(zip.CreateEntry("products.xlsx").Open())) writer.Write("not really excel");
            }

            var upload = new Client.Models.FileUploadModel { CustomProperties = { ["Name"] = "Products", ["deleteExisting"] = true } };
            upload.Files.Add(new Client.Models.FileUploadModel.FileModel { LocalPath = zipPath });

            var (status, body, _) = await SendWithClient("POST", "/api/v1/Uploads/ImportFiles", upload);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            var files = JArray.Parse(body).OrderBy(x => (string)x["FileName"]).ToList();
            Assert.That(files.Select(x => ((string)x["FileName"], (string)x["Name"], (bool)x["Inserted"], (bool)x["IsSupportedByProfile"])),
                Is.EqualTo(new[] { ("products.csv", "my-file-1", true, true), ("products.xlsx", "my-file-1", true, false) }));
            Assert.That((string)files[0]["MediaType"], Is.EqualTo("text/csv"));
        }

        [Test]
        public async Task SaveFile_reads_the_parameters_of_the_file_part()
        {
            var data = new byte[] { 5, 4, 3, 2, 1 };
            var upload = new Client.Models.FileUploadModel();
            upload.Files.Add(new Client.Models.FileUploadModel.FileModel
            {
                LocalPath = WriteFile("doc.pdf", data),
                Path = "content/docs/doc.pdf",
                IsTransient = false,
                DuplicateFileHandling = Client.Models.DuplicateFileHandling.Rename
            });

            var (status, body, _) = await SendWithClient("POST", "/odata/v1/MediaFiles/SaveFile", upload);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(_authorizedPermissions, Does.Contain(Permissions.Media.Upload));
            Assert.That(_savedFiles.Select(x => (x.Path, x.IsTransient, x.Handling)), Is.EqualTo(new[] { ("content/docs/doc.pdf", false, DuplicateFileHandling.Rename) }));
            Assert.That(_savedFiles[0].Data, Is.EqualTo(data));
            var saved = JObject.Parse(body);
            Assert.That(((int)saved["Id"], (string)saved["Path"], (string)saved["File"]["Name"]), Is.EqualTo((101, "content/docs/doc.pdf", "doc.pdf")), body);
        }

        [Test]
        public async Task MediaFiles_query_returns_files()
        {
            var (status, body, _) = await SendWithClient("GET", "/odata/v1/MediaFiles?$top=3");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            var files = (JArray)JObject.Parse(body)["value"];
            Assert.That(files.Select(x => (int)x["Id"]), Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public async Task Media_and_download_routes_are_registered()
        {
            // Every action of the three controllers is reachable at its old OData path: the request is refused only by the signature.
            var paths = new[]
            {
                ("GET", "/odata/v1/MediaFiles(1)"), ("GET", "/odata/v1/MediaFiles/GetFilesByIds(Ids=[1,2])"), ("GET", "/odata/v1/MediaFiles/Download(Id=1)"),
                ("POST", "/odata/v1/MediaFiles/GetFileByPath"), ("POST", "/odata/v1/MediaFiles/SearchFiles"), ("POST", "/odata/v1/MediaFiles(1)/MoveFile"),
                ("POST", "/odata/v1/MediaFiles(1)/DeleteFile"), ("POST", "/odata/v1/MediaFiles/CountFilesGrouped"),
                ("GET", "/odata/v1/MediaFolders"), ("GET", "/odata/v1/MediaFolders/GetRootNode"), ("GET", "/odata/v1/MediaFolders/GetRootNode()"), ("POST", "/odata/v1/MediaFolders/CreateFolder"),
                ("POST", "/odata/v1/MediaFolders/DeleteFolder"),
                ("GET", "/odata/v1/Downloads"), ("GET", "/odata/v1/Downloads(1)"), ("GET", "/odata/v1/Downloads(1)/DownloadUrl"),
                ("POST", "/odata/v1/Downloads"), ("PUT", "/odata/v1/Downloads(1)"), ("PATCH", "/odata/v1/Downloads(1)"), ("DELETE", "/odata/v1/Downloads(1)")
            };

            foreach (var (method, path) in paths)
            {
                var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), $"{method} {path}");
            }
        }

        [TestCase("/odata/v1/MediaFolders/GetRootNode")]
        [TestCase("/odata/v1/MediaFolders/GetRootNode()")]
        public async Task GetRootNode_is_called_with_and_without_parentheses(string path)
        {
            var (status, body, _) = await SendWithClient("GET", path);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            var nodes = (JArray)JObject.Parse(body)["value"];
            Assert.That(nodes.Select(x => ((int)x["Id"], (string)x["Name"])), Is.EqualTo(new[] { (0, "Root"), (CatalogAlbumId, "catalog") }), body);
        }

        [Test]
        public async Task MediaFiles_write_endpoints_are_forbidden()
        {
            foreach (var method in new[] { "PUT", "PATCH", "DELETE" })
            {
                var (status, body, _) = await SendWithClient(method, "/odata/v1/MediaFiles(1)", content: method == "DELETE" ? null : "{}");
                Assert.That(status, Is.EqualTo(HttpStatusCode.Forbidden), method + ": " + body);
            }
        }
    }
}
