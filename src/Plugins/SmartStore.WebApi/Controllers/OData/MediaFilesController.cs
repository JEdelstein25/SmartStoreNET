using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Security;
using SmartStore.Services.Media;
using SmartStore.Utilities;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Caching;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;
using SmartStore.WebApi.Models.OData.Media;

namespace SmartStore.WebApi.Controllers.OData
{
    /// <remarks>
    /// Some endpoints are accessible via POST where you would expect GET.
    /// That's because a function like GET /MediaFiles/FileExists(Path='content/my-file.jpg') would never work (HTTP status 404).
    /// The actions and functions are registered in <see cref="WebApiConfigurationProvider"/>.
    /// </remarks>
    [IEEE754Compatible]
    public class MediaFilesController : WebApiEntityController<MediaFile, IMediaService>
    {
        public static MediaLoadFlags _defaultLoadFlags = MediaLoadFlags.AsNoTracking | MediaLoadFlags.WithTags | MediaLoadFlags.WithTracks | MediaLoadFlags.WithFolder;

        // GET /MediaFiles
        [WebApiQueryable]
        [WebApiAuthenticate]
        public IActionResult Get()
        {
            return Ok(GetEntitySet());
        }

        // GET /MediaFiles(123)
        [WebApiQueryable]
        [WebApiAuthenticate]
        public IActionResult Get(int key)
        {
            var file = Service.GetFileById(key, _defaultLoadFlags);

            return Ok(Convert(file));
        }

        [WebApiAuthenticate]
        public IActionResult GetProperty(int key, string propertyName)
        {
            // Because of the return object, the method makes little sense here.
            return StatusCode(StatusCodes.Status501NotImplemented);
        }

        public IActionResult Post()
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        public IActionResult Put(int key)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        public IActionResult Patch(int key)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        public IActionResult Delete(int key)
        {
            // Insufficient endpoint. Parameters required but ODataActionParameters not possible here.
            // Query string parameters less good because not part of the EDM.
            // So use action method "DeleteFile" instead to trigger the corresponding service method.

            return StatusCode(StatusCodes.Status403Forbidden);
        }

        #region Actions and functions

        /// POST /MediaFiles/GetFileByPath {"Path":"content/my-file.jpg"}
        [HttpPost, WebApiQueryable]
        [WebApiAuthenticate]
        public IActionResult GetFileByPath([FromBody] ODataActionParameters parameters)
        {
            FileItemInfo file = null;

            this.ProcessEntity(() =>
            {
                var path = parameters.GetValueSafe<string>("Path");
                var result = Service.GetFileByPath(path, _defaultLoadFlags);
                file = Convert(result);
            });

            return Ok(file);
        }

        /// GET /MediaFiles/GetFilesByIds(Ids=[1,2,3])
        /// <remarks>OData routes a function only when the parameter names match the EDM's exactly (Ids, Id).</remarks>
        [HttpGet, WebApiQueryable]
        [WebApiAuthenticate]
        public IActionResult GetFilesByIds([FromODataUri] int[] Ids)
        {
            var ids = Ids;
            IQueryable<FileItemInfo> files = null;

            this.ProcessEntity(() =>
            {
                if (ids?.Any() ?? false)
                {
                    var mediaFiles = Service.GetFilesByIds(ids.ToArray(), _defaultLoadFlags);

                    files = mediaFiles.Select(x => Convert(x)).AsQueryable();
                }
            });

            return Ok(files ?? new List<FileItemInfo>().AsQueryable());
        }

        /// GET /MediaFiles/Download(Id=123)
        [HttpGet]
        [WebApiAuthenticate]
        public IActionResult Download(int Id)
        {
            var id = Id;
            var file = Service.GetFileById(id);
            if (file == null)
            {
                return NotFound();
            }

            if (file.Name.HasValue())
            {
                var contentDisposition = new ContentDispositionHeaderValue("inline");
                contentDisposition.SetHttpFileName(PathHelper.SanitizeFileName(file.Name));
                Response.Headers[HeaderNames.ContentDisposition] = contentDisposition.ToString();
            }

            return File(file.OpenRead(), file.MimeType);
        }

        /// POST /MediaFiles/SearchFiles {"Query":{"FolderId":7,"Extensions":["jpg"], ...}}
        [HttpPost, WebApiQueryable]
        [WebApiAuthenticate]
        public async Task<IActionResult> SearchFiles([FromBody] ODataActionParameters parameters)
        {
            MediaSearchResult result = null;

            await this.ProcessEntityAsync(async () =>
            {
                var maxTop = HttpContext.RequestServices.GetRequiredService<WebApiCachingControllingData>().Data().MaxTop;
                var query = parameters.GetValueSafe<MediaSearchQuery>("Query") ?? new MediaSearchQuery { PageSize = maxTop };

                query.PageSize = Math.Min(query.PageSize, maxTop);

                result = await Service.SearchFilesAsync(query, _defaultLoadFlags);
            });

            return Ok(result.Select(x => Convert(x)).AsQueryable());
        }

        /// POST /MediaFiles/FileExists {"Path":"content/my-file.jpg"}
        [HttpPost]
        [WebApiAuthenticate]
        public IActionResult FileExists([FromBody] ODataActionParameters parameters)
        {
            var fileExists = false;

            this.ProcessEntity(() =>
            {
                var path = parameters.GetValueSafe<string>("Path");
                fileExists = Service.FileExists(path);
            });

            return Ok(fileExists);
        }

        /// POST /MediaFiles/CheckUniqueFileName {"Path":"content/my-file.jpg"}
        [HttpPost]
        [WebApiAuthenticate]
        public IActionResult CheckUniqueFileName([FromBody] ODataActionParameters parameters)
        {
            var result = new CheckUniquenessResult();

            this.ProcessEntity(() =>
            {
                var path = parameters.GetValueSafe<string>("Path");

                result.Result = Service.CheckUniqueFileName(path, out string newPath);
                result.NewPath = newPath;
            });

            return Ok(result);
        }

        /// POST /MediaFiles/CountFiles {"Query":{"FolderId":7,"Extensions":["jpg"], ...}}
        [HttpPost]
        [WebApiAuthenticate]
        public async Task<IActionResult> CountFiles([FromBody] ODataActionParameters parameters)
        {
            var count = 0;

            await this.ProcessEntityAsync(async () =>
            {
                var query = parameters.GetValueSafe<MediaSearchQuery>("Query");
                count = await Service.CountFilesAsync(query ?? new MediaSearchQuery());
            });

            return Ok(count);
        }

        /// POST /MediaFiles/CountFilesGrouped {"Filter":{"Term":"my image","Extensions":["jpg"], ...}}
        [HttpPost]
        [WebApiAuthenticate]
        public IActionResult CountFilesGrouped([FromBody] ODataActionParameters parameters)
        {
            MediaCountResult result = null;

            this.ProcessEntity(() =>
            {
                var query = parameters.GetValueSafe<MediaFilesFilter>("Filter");
                var res = Service.CountFilesGrouped(query ?? new MediaFilesFilter());

                result = new MediaCountResult
                {
                    Total = res.Total,
                    Trash = res.Trash,
                    Unassigned = res.Unassigned,
                    Transient = res.Transient,
                    Orphan = res.Orphan
                };

                result.Folders = res.Folders
                    .Select(x => new MediaCountResult.FolderCount
                    {
                        FolderId = x.Key,
                        Count = x.Value
                    })
                    .ToList();
            });

            return Ok(result);
        }

        /// POST /MediaFiles(123)/MoveFile {"DestinationFileName":"content/updated-file-name.jpg"}
        [HttpPost, WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Update)]
        public IActionResult MoveFile(int key, [FromBody] ODataActionParameters parameters)
        {
            FileItemInfo movedFile = null;

            this.ProcessEntity(() =>
            {
                var file = Service.GetFileById(key);
                if (file == null)
                {
                    throw Request.NotFoundException(WebApiGlobal.Error.EntityNotFound.FormatInvariant(key));
                }

                var destinationFileName = parameters.GetValueSafe<string>("DestinationFileName");
                var duplicateFileHandling = parameters.GetValueSafe("DuplicateFileHandling", DuplicateFileHandling.ThrowError);

                var result = Service.MoveFile(file.File, destinationFileName, duplicateFileHandling);
                movedFile = Convert(result);
            });

            return Ok(movedFile);
        }

        /// POST /MediaFiles(123)/CopyFile {"DestinationFileName":"content/new-file.jpg"}
        [HttpPost, WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Update)]
        public IActionResult CopyFile(int key, [FromBody] ODataActionParameters parameters)
        {
            MediaFileOperationResult opResult = null;

            this.ProcessEntity(() =>
            {
                var file = Service.GetFileById(key);
                if (file == null)
                {
                    throw Request.NotFoundException(WebApiGlobal.Error.EntityNotFound.FormatInvariant(key));
                }

                var destinationFileName = parameters.GetValueSafe<string>("DestinationFileName");
                var duplicateFileHandling = parameters.GetValueSafe("DuplicateFileHandling", DuplicateFileHandling.ThrowError);

                var result = Service.CopyFile(file, destinationFileName, duplicateFileHandling);

                opResult = new MediaFileOperationResult
                {
                    DestinationFileId = result.DestinationFile.Id,
                    IsDuplicate = result.IsDuplicate,
                    UniquePath = result.UniquePath
                };
            });

            return Ok(opResult);
        }

        /// POST /MediaFiles(123)/DeleteFile {"Permanent":false}
        [HttpPost]
        [WebApiAuthenticate(Permission = Permissions.Media.Delete)]
        public IActionResult DeleteFile(int key, [FromBody] ODataActionParameters parameters)
        {
            this.ProcessEntity(() =>
            {
                var file = Service.GetFileById(key);
                if (file == null)
                {
                    throw Request.NotFoundException(WebApiGlobal.Error.EntityNotFound.FormatInvariant(key));
                }

                var permanent = parameters.GetValueSafe<bool>("Permanent");
                var force = parameters.GetValueSafe("Force", false);

                Service.DeleteFile(file.File, permanent, force);
            });

            return NoContent();
        }

        /// POST /MediaFiles/SaveFile <multipart data of a single file>
        /// The file's content-disposition header carries the parameters Path, IsTransient and DuplicateFileHandling.
        [HttpPost, WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Media.Upload)]
        [RequestSizeLimit(WebApiStartup.MaxUploadSize), RequestFormLimits(MultipartBodyLengthLimit = WebApiStartup.MaxUploadSize)]
        public async Task<IActionResult> SaveFile()
        {
            if (!Request.IsMultipartContent())
            {
                return StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            FileItemInfo savedFile = null;
            var form = await Request.ReadFormAsync(HttpContext.RequestAborted);

            if (form.Files.Count == 0)
            {
                return BadRequest("Missing multipart file data.");
            }
            if (form.Files.Count > 1)
            {
                return BadRequest("Send one file per request, not multiple.");
            }

            var file = form.Files[0];
            var cd = System.Net.Http.Headers.ContentDispositionHeaderValue.Parse(file.ContentDisposition);

            if (!(cd.Parameters?.Any() ?? false))
            {
                return BadRequest("Missing file parameters in content-disposition header.");
            }

            await this.ProcessEntityAsync(async () =>
            {
                var path = cd.Parameters.FirstOrDefault(x => x.Name == "Path")?.Value.ToUnquoted();
                var isTransient = cd.Parameters.FirstOrDefault(x => x.Name == "IsTransient")?.Value?.ToUnquoted()?.ToBool(true) ?? true;

                var rawDuplicateFileHandling = cd.Parameters.FirstOrDefault(x => x.Name == "DuplicateFileHandling")?.Value?.ToUnquoted();
                Enum.TryParse<DuplicateFileHandling>(rawDuplicateFileHandling.EmptyNull(), out var duplicateFileHandling);

                using (var stream = file.OpenReadStream())
                {
                    var result = await Service.SaveFileAsync(path, stream, isTransient, duplicateFileHandling);
                    savedFile = Convert(result);
                }
            });

            return Ok(savedFile);
        }

        #endregion

        #region Utilities

        private FileItemInfo Convert(MediaFileInfo file)
        {
            if (file != null)
            {
                var item = MiniMapper.Map<MediaFileInfo, FileItemInfo>(file, CultureInfo.InvariantCulture);
                return item;
            }

            return null;
        }

        #endregion
    }
}
