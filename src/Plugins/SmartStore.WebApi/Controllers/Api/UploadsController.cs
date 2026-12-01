using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.IO;
using SmartStore.Core.Security;
using SmartStore.Services.Catalog;
using SmartStore.Services.DataExchange.Import;
using SmartStore.Services.Media;
using SmartStore.Services.Stores;
using SmartStore.Services.Tasks;
using SmartStore.Utilities;
using SmartStore.Utilities.Threading;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;
using SmartStore.WebApi.Models.Api;

namespace SmartStore.WebApi.Controllers.Api
{
    /// <summary>
    /// Multipart uploads on api/v1/Uploads/{action}. The non-file fields identify the entity (such as Id or Sku),
    /// the file parts can carry custom content-disposition parameters (such as PictureId).
    /// </summary>
    public class UploadsController : ControllerBase
    {
        private static readonly ReaderWriterLockSlim _rwLock = new ReaderWriterLockSlim();

        private readonly IDbContext _dbContext;
        private readonly Lazy<IProductService> _productService;
        private readonly Lazy<IMediaService> _mediaService;
        private readonly Lazy<IFolderService> _folderService;
        private readonly Lazy<IImportProfileService> _importProfileService;
        private readonly Lazy<IStoreService> _storeService;
        private readonly Lazy<IPermissionService> _permissionService;
        private readonly Lazy<ITaskScheduler> _taskScheduler;
        private readonly Lazy<IWorkContext> _workContext;
        private readonly Lazy<IStoreContext> _storeContext;
        private readonly Lazy<MediaSettings> _mediaSettings;

        public UploadsController(
            IDbContext dbContext,
            Lazy<IProductService> productService,
            Lazy<IMediaService> mediaService,
            Lazy<IFolderService> folderService,
            Lazy<IImportProfileService> importProfileService,
            Lazy<IStoreService> storeService,
            Lazy<IPermissionService> permissionService,
            Lazy<ITaskScheduler> taskScheduler,
            Lazy<IWorkContext> workContext,
            Lazy<IStoreContext> storeContext,
            Lazy<MediaSettings> mediaSettings)
        {
            _dbContext = dbContext;
            _productService = productService;
            _mediaService = mediaService;
            _folderService = folderService;
            _importProfileService = importProfileService;
            _storeService = storeService;
            _permissionService = permissionService;
            _taskScheduler = taskScheduler;
            _workContext = workContext;
            _storeContext = storeContext;
            _mediaSettings = mediaSettings;
        }

        [HttpPost, WebApiAuthenticate(Permission = Permissions.Catalog.Product.EditPicture)]
        [WebApiQueryable]
        [RequestSizeLimit(WebApiStartup.MaxUploadSize), RequestFormLimits(MultipartBodyLengthLimit = WebApiStartup.MaxUploadSize)]
        public async Task<IActionResult> ProductImages()
        {
            if (!Request.IsMultipartContent())
            {
                return StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            Product entity = null;
            string identifier = null;
            var identifiers = new[] { "Id", "Sku", "Gtin", "Mpn" };
            var result = new List<UploadImage>();
            var form = await Request.ReadFormAsync(HttpContext.RequestAborted);

            // Find product entity.
            foreach (var key in form.Keys.Where(x => identifiers.Contains(x)))
            {
                identifier = form[key].FirstOrDefault();
                switch (key)
                {
                    case "Id":
                        entity = _productService.Value.GetProductById(identifier.ToInt());
                        break;
                    case "Sku":
                        entity = _productService.Value.GetProductBySku(identifier);
                        break;
                    case "Gtin":
                        entity = _productService.Value.GetProductByGtin(identifier);
                        break;
                    case "Mpn":
                        entity = _productService.Value.GetProductByManufacturerPartNumber(identifier);
                        break;
                }

                if (entity != null)
                {
                    break;
                }
            }

            if (entity == null)
            {
                throw Request.NotFoundException(WebApiGlobal.Error.EntityNotFound.FormatInvariant(identifier.NaIfEmpty()));
            }

            // Process files.
            await this.ProcessEntityAsync(async () =>
            {
                var storeUrl = _storeService.Value.GetHost(_storeContext.Value.CurrentStore);
                var displayOrder = entity.ProductPictures.Any()
                    ? entity.ProductPictures.Max(x => x.DisplayOrder)
                    : 0;

                var files = entity.ProductPictures.Select(x => x.MediaFile);
                var catalogAlbumId = _folderService.Value.GetNodeByPath(SystemAlbumProvider.Catalog).Value.Id;

                foreach (var file in form.Files)
                {
                    var image = new UploadImage(file);
                    if (image.FileName.IsEmpty())
                    {
                        image.FileName = Path.GetRandomFileName();
                    }

                    using (var stream = file.OpenReadStream())
                    {
                        if (image.PictureId != 0 && (image.Picture = files.FirstOrDefault(x => x.Id == image.PictureId)) != null)
                        {
                            image.Exists = true;

                            var fileInfo = _mediaService.Value.ConvertMediaFile(image.Picture);
                            var path = fileInfo.Path;
                            var existingFile = await _mediaService.Value.SaveFileAsync(path, stream, false, DuplicateFileHandling.Overwrite);

                            if (existingFile == null || existingFile.Id != image.Picture.Id)
                            {
                                throw Request.InternalServerErrorException(new Exception($"Failed to update existing product image: id {image.Picture.Id}, path '{path.NaIfEmpty()}'."));
                            }
                        }
                        else
                        {
                            // Important notes to avoid image duplicates:
                            // a) if TinyImage compresses the image, FindEqualFile will never find an equal image here.
                            // We have to live with that. There is no ad-hoc solution for it.
                            // b) MediaSettings.MaximumImageSize (default is 2048 pixel) must be large enough to prevent the image processor from resizing it.

                            MediaFile sourceFile = null;

                            if (_mediaService.Value.FindEqualFile(stream, files, true, out var assignedFile))
                            {
                                image.Exists = true;
                                image.Picture = assignedFile;
                            }
                            else if (_mediaService.Value.FindEqualFile(stream, image.FileName, catalogAlbumId, true, out sourceFile))
                            {
                                image.Exists = true;
                                image.Picture = sourceFile;
                            }
                            else
                            {
                                var path = _mediaService.Value.CombinePaths(SystemAlbumProvider.Catalog, image.FileName);
                                var newFile = await _mediaService.Value.SaveFileAsync(path, stream, false, DuplicateFileHandling.Rename);
                                sourceFile = newFile?.File;

                                image.Inserted = sourceFile != null;
                                image.Picture = sourceFile;
                            }

                            if (sourceFile?.Id > 0)
                            {
                                _productService.Value.InsertProductPicture(new ProductMediaFile
                                {
                                    MediaFileId = sourceFile.Id,
                                    ProductId = entity.Id,
                                    DisplayOrder = ++displayOrder
                                });
                            }
                        }

                        if (image.Picture != null)
                        {
                            // Prevent "failed to serialize the response body".
                            _dbContext.LoadCollection(image.Picture, (MediaFile x) => x.ProductMediaFiles);

                            image.PictureId = image.Picture.Id;
                            image.ImageUrl = _mediaService.Value.GetUrl(image.Picture, _mediaSettings.Value.ProductDetailsPictureSize, storeUrl, false);
                            image.ThumbImageUrl = _mediaService.Value.GetUrl(image.Picture, _mediaSettings.Value.ProductThumbPictureSize, storeUrl, false);
                            image.FullSizeImageUrl = _mediaService.Value.GetUrl(image.Picture, 0, storeUrl, false);
                        }
                    }

                    result.Add(image);
                }
            });

            return Ok(result.AsQueryable());
        }

        [HttpPost, WebApiAuthenticate(Permission = Permissions.Configuration.Import.Execute)]
        [WebApiQueryable]
        [RequestSizeLimit(WebApiStartup.MaxUploadSize), RequestFormLimits(MultipartBodyLengthLimit = WebApiStartup.MaxUploadSize)]
        public async Task<IActionResult> ImportFiles()
        {
            if (!Request.IsMultipartContent())
            {
                return StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            ImportProfile profile = null;
            string identifier = null;
            var form = await Request.ReadFormAsync(HttpContext.RequestAborted);

            // Find import profile.
            if (form.ContainsKey("Id"))
            {
                identifier = form["Id"].FirstOrDefault();
                profile = _importProfileService.Value.GetImportProfileById(identifier.ToInt());
            }
            else if (form.ContainsKey("Name"))
            {
                identifier = form["Name"].FirstOrDefault();
                profile = _importProfileService.Value.GetImportProfileByName(identifier);
            }

            if (profile == null)
            {
                throw Request.NotFoundException(WebApiGlobal.Error.EntityNotFound.FormatInvariant(identifier.NaIfEmpty()));
            }

            var startImport = false;
            var deleteExisting = false;
            var result = new List<UploadImportFile>();
            var importFolder = profile.GetImportFolder(true, true);
            var csvTypes = new string[] { ".csv", ".txt", ".tab" };
            var tempDir = FileSystemHelper.TempDirTenant(Guid.NewGuid().ToString());

            if (form.ContainsKey("deleteExisting"))
            {
                var strDeleteExisting = form["deleteExisting"].FirstOrDefault();
                deleteExisting = strDeleteExisting.HasValue() && strDeleteExisting.ToBool();
            }

            if (form.ContainsKey("startImport"))
            {
                var strStartImport = form["startImport"].FirstOrDefault();
                startImport = strStartImport.HasValue() && strStartImport.ToBool();
            }

            try
            {
                // Save and unzip files.
                var unzippedFiles = new List<(UploadImportFile Import, string LocalFileName)>();

                foreach (var file in form.Files)
                {
                    var contentDisposition = ContentDispositionHeaderValue.Parse(file.ContentDisposition);
                    var import = new UploadImportFile(contentDisposition, file.ContentType);
                    var localFileName = Path.Combine(tempDir, Path.GetRandomFileName());

                    using (var stream = System.IO.File.Create(localFileName))
                    {
                        await file.CopyToAsync(stream, HttpContext.RequestAborted);
                    }

                    if (import.FileExtension.IsCaseInsensitiveEqual(".zip"))
                    {
                        var subDir = Path.Combine(tempDir, Guid.NewGuid().ToString());
                        ZipFile.ExtractToDirectory(localFileName, subDir);
                        FileSystemHelper.DeleteFile(localFileName);

                        foreach (var unzippedFile in Directory.GetFiles(subDir, "*.*"))
                        {
                            // The headers of the zip file, with the name and media type of the unzipped file.
                            var unzippedDisposition = ContentDispositionHeaderValue.Parse(contentDisposition.ToString());
                            unzippedDisposition.Name = contentDisposition.Name.ToUnquoted();
                            unzippedDisposition.FileName = Path.GetFileName(unzippedFile);

                            unzippedFiles.Add((new UploadImportFile(unzippedDisposition, MimeTypes.MapNameToMimeType(unzippedFile)), unzippedFile));
                        }
                    }
                    else
                    {
                        unzippedFiles.Add((import, localFileName));
                    }
                }

                // Copy files to import folder.
                if (unzippedFiles.Any())
                {
                    using (_rwLock.GetWriteLock())
                    {
                        if (deleteExisting)
                        {
                            FileSystemHelper.ClearDirectory(importFolder, false);
                        }

                        foreach (var (import, localFileName) in unzippedFiles)
                        {
                            var destPath = Path.Combine(importFolder, import.FileName);

                            import.Exists = System.IO.File.Exists(destPath);

                            switch (profile.FileType)
                            {
                                case ImportFileType.XLSX:
                                    import.IsSupportedByProfile = import.FileExtension.IsCaseInsensitiveEqual(".xlsx");
                                    break;
                                case ImportFileType.CSV:
                                    import.IsSupportedByProfile = csvTypes.Contains(import.FileExtension, StringComparer.OrdinalIgnoreCase);
                                    break;
                            }

                            import.Inserted = FileSystemHelper.CopyFile(localFileName, destPath);

                            result.Add(import);
                        }
                    }
                }
            }
            finally
            {
                FileSystemHelper.ClearDirectory(tempDir, true);
            }

            if (startImport)
            {
                var customer = _workContext.Value.CurrentCustomer;

                if (_permissionService.Value.Authorize(Permissions.System.ScheduleTask.Execute, customer))
                {
                    _taskScheduler.Value.RunSingleTask(profile.SchedulingTaskId, new Dictionary<string, string>
                    {
                        { TaskExecutor.CurrentCustomerIdParamName, customer.Id.ToString() },
                        { TaskExecutor.CurrentStoreIdParamName, _storeContext.Value.CurrentStore.Id.ToString() }
                    });
                }
            }

            return Ok(result.AsQueryable());
        }
    }
}
