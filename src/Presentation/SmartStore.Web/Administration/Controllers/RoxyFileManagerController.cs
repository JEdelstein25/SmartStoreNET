using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using SmartStore.Core.IO;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Security;
using SmartStore.Services.Media;
using SmartStore.Utilities;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;

namespace SmartStore.Admin.Controllers
{
    [AdminAuthorize]
    public class RoxyFileManagerController : AdminControllerBase
    {
        private const string CONFIG_FILE = "~/Administration/Content/filemanager/conf.json";

        private string _fileRoot = null;
        private Dictionary<string, string> _lang = null;
        private Dictionary<string, string> _roxySettings = null;

        private readonly IMediaTypeResolver _mediaTypeResolver;
        private readonly MediaHelper _mediaHelper;
        private readonly IMediaFileSystem _fileSystem;
        private readonly ILocalizationFileResolver _locFileResolver;

        private readonly AlbumInfo _album;

        // Handlers write their JSON or script output here, or set a file result; ProcessRequest returns either.
        private readonly StringBuilder _output = new StringBuilder();
        private string _contentType = "text/html; charset=utf-8";
        private IActionResult _fileResult;

        public RoxyFileManagerController(
            IMediaService mediaService,
            IFolderService folderService,
            IAlbumRegistry albumRegistry,
            IMediaTypeResolver mediaTypeResolver,
            MediaHelper mediaHelper,
            MediaExceptionFactory exceptionFactory,
            //IMediaFileSystem fileSystem,
            ILocalizationFileResolver locFileResolver)
        {
            _mediaTypeResolver = mediaTypeResolver;
            _mediaHelper = mediaHelper;
            _locFileResolver = locFileResolver;

            _album = albumRegistry.GetAlbumByName(SystemAlbumProvider.Files);
            _fileSystem = new MediaServiceFileSystemAdapter(mediaService, folderService, _mediaHelper, exceptionFactory);
            _fileRoot = _album.Name;

            //_fileSystem = fileSystem;
            //_fileRoot = "Uploaded";
        }

        #region Utilities

        private void Write(object obj)
        {
            var json = JsonConvert.SerializeObject(obj);
            _output.Append(json);
        }

        private Dictionary<string, string> ParseJson(string path)
        {
            try
            {
                var json = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8);
                return JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
            }
            catch (Exception ex)
            {
                ex.Dump();
                return new Dictionary<string, string>();
            }
        }

        private string LangRes(string name)
        {
            if (_lang == null)
            {
                var locFile = _locFileResolver.Resolve(Services.WorkContext.WorkingLanguage.UniqueSeoCode, "~/Administration/Content/filemanager/lang/", "*.js");

                if (locFile == null)
                {
                    return name;
                }

                var js = System.IO.File.ReadAllText(CommonHelper.MapPath(locFile.VirtualPath));
                var objStart = js.IndexOf("{");
                var json = js.Substring(objStart);

                _lang = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
            }

            return _lang.Get(name) ?? name;
        }

        private string GetSetting(string name)
        {
            if (_roxySettings == null)
            {
                _roxySettings = ParseJson(CommonHelper.MapPath(CONFIG_FILE));
            }

            if (_roxySettings.TryGetValue(name, out var result))
            {
                return result;
            }

            return result.EmptyNull();
        }

        private bool IsAllowedFileType(string extension)
        {
            var result = false;
            extension = extension.EmptyNull().ToLower().Replace(".", "");

            var setting = GetSetting("FORBIDDEN_UPLOADS").EmptyNull().Trim().ToLower();
            if (setting.HasValue())
            {
                var tmp = new ArrayList();
                tmp.AddRange(Regex.Split(setting, "\\s+"));
                if (!tmp.Contains(extension))
                    result = true;
            }

            setting = GetSetting("ALLOWED_UPLOADS").EmptyNull().Trim().ToLower();
            if (setting.HasValue())
            {
                var tmp = new ArrayList();
                tmp.AddRange(Regex.Split(setting, "\\s+"));
                if (!tmp.Contains(extension))
                    result = false;
            }

            return result;
        }

        private string GetResultString(string message = null, string type = "ok")
        {
            var result = new
            {
                res = type,
                msg = message.EmptyNull().Replace("\"", "\\\"")
            };

            return JsonConvert.SerializeObject(result);
            //return "{\"res\":\"" + type + "\",\"msg\":\"" + message.EmptyNull().Replace("\"", "\\\"") + "\"}";
        }

        private bool IsAjaxUpload()
        {
            return Request.IsAjaxRequest() || Param("method") == "ajax";
        }

        /// <summary>Reads a value from the query string or the posted form, as MVC 5's Request[name] did.</summary>
        private string Param(string name)
        {
            string value = Request.Query[name];
            if (value == null && Request.HasFormContentType)
            {
                value = Request.Form[name];
            }

            return value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private string GetMimeType(IFile file)
        {
            return (file as MediaFileInfo)?.MimeType ?? MimeTypes.MapNameToMimeType(file.Name);
        }

        internal class RoxyFolder
        {
            public IFolder Folder { get; set; }
            public string DisplayName { get; set; }
            public int SubFolders { get; set; }
        }

        #endregion

        #region Views

        public ActionResult Index(string type)
        {
            return View();
        }

        #endregion

        #region File system

        private string FileRoot
        {
            get
            {
                if (_fileRoot == null)
                {
                    _fileRoot = GetSetting("FILES_ROOT");

                    var sessionPathKey = GetSetting("SESSION_PATH_KEY");

                    var sessionPath = sessionPathKey.HasValue()
                        ? HttpContext.Features.Get<ISessionFeature>()?.Session?.GetString(sessionPathKey)
                        : null;
                    if (sessionPath != null)
                        _fileRoot = sessionPath;

                    if (_fileRoot.IsEmpty())
                        _fileRoot = _album.Name;
                }

                return _fileRoot;
            }
        }

        private string GetRelativePath(string path)
        {
            if (path.IsWebUrl())
            {
                var uri = new Uri(path);
                path = uri.PathAndQuery;
            }

            return (_fileSystem.GetStoragePath(path) ?? path).TrimStart('/', '\\');
        }

        private IEnumerable<IFile> GetFiles(string path, string type)
        {
            var files = _fileSystem.ListFiles(GetRelativePath(path));

            if (type.IsEmpty() || type == "#")
            {
                return files;
            }

            type = type.ToLowerInvariant();
            bool predicate(IFile x)
            {
                return _mediaTypeResolver.Resolve(x.Extension) == type;
            }

            return files.Where(predicate);
        }

        private long CountFiles(string path, string type)
        {
            if (_fileSystem.IsCloudStorage)
            {
                // Dont't count, it's expensive!
                return 0;
            }

            Func<string, bool> predicate = null;

            if (type.HasValue() && type != "#")
            {
                type = type.ToLowerInvariant();
                predicate = x => _mediaTypeResolver.Resolve(Path.GetExtension(x)) == type;
            }

            return _fileSystem.CountFiles(path, "*", predicate, false);
        }

        private void ListDirTree(string type)
        {
            var root = _fileSystem.GetFolder(FileRoot);
            var folders = ListDirs(FileRoot);
            var rootName = FileRoot;

            if (root is MediaFolderInfo fi && fi.Node.Value.ResKey.HasValue())
            {
                rootName = T(fi.Node.Value.ResKey);
            }

            folders.Insert(0, new RoxyFolder
            {
                Folder = root,
                DisplayName = rootName,
                SubFolders = folders.Count
            });

            var result = folders
                .Select(x =>
                {
                    var numFiles = CountFiles(x.Folder.Path, type);
                    return new
                    {
                        p = x.Folder.Path.Replace('\\', '/'),
                        n = x.DisplayName,
                        f = numFiles,
                        d = x.SubFolders
                    };
                })
                .ToArray();

            Write(result);
        }

        private List<RoxyFolder> ListDirs(string path)
        {
            var result = new List<RoxyFolder>();

            _fileSystem.ListFolders(path).Each(x =>
            {
                var subFolders = ListDirs(x.Path);

                result.Add(new RoxyFolder
                {
                    Folder = x,
                    SubFolders = subFolders.Count
                });

                result.AddRange(subFolders);
            });

            return result;
        }

        private void ListFiles(string path, string type)
        {
            var files = GetFiles(GetRelativePath(path), type);

            var result = files.Select(x => new
            {
                p = _fileSystem.GetPublicUrl(x),
                t = x.LastUpdated.ToUnixTime().ToString(),
                m = GetMimeType(x),
                s = x.Size.ToString(),
                w = x.Dimensions.Width.ToString(),
                h = x.Dimensions.Height.ToString()
            }).ToArray();

            Write(result);
        }

        private void DownloadFile(string path)
        {
            path = GetRelativePath(path);
            if (!_fileSystem.FileExists(path))
                return;

            var file = _fileSystem.GetFile(path);

            try
            {
                _fileResult = File(file.OpenRead(), GetMimeType(file), file.Name);
            }
            catch (IOException)
            {
                throw new Exception(T("Admin.Common.FileInUse"));
            }
        }

        private void DownloadDir(string path)
        {
            path = GetRelativePath(path);

            var folder = _fileSystem.GetFolder(path);
            if (!folder.Exists)
            {
                throw new DirectoryNotFoundException($"Directory '{path}' does not exist.");
            }


            var files = GetFiles(path, null).DistinctBy(x => x.Name).ToList();

            // Create zip file
            var zipFilePath = Path.Combine(FileSystemHelper.TempDirTenant(), folder.Name + "-media.zip");
            FileSystemHelper.DeleteFile(zipFilePath);

            using (var zipFile = ZipFile.Open(zipFilePath, ZipArchiveMode.Create))
            {
                foreach (var file in files)
                {
                    using (var fileStream = file.OpenRead())
                    {
                        var entry = zipFile.CreateEntry(file.Name, CompressionLevel.Fastest);

                        DateTime lastWriteTime = file.LastUpdated;
                        if ((lastWriteTime.Year < 1980) || (lastWriteTime.Year > 2107))
                        {
                            lastWriteTime = new DateTime(1980, 1, 1, 0, 0, 0);
                        }
                        entry.LastWriteTime = lastWriteTime;

                        using (var entryStream = entry.Open())
                        {
                            fileStream.CopyTo(entryStream);
                        }
                    }
                }
            }

            // The temp file is deleted once the response has sent it.
            var zipStream = new FileStream(zipFilePath, FileMode.Open, FileAccess.Read, FileShare.None, 4096, FileOptions.DeleteOnClose);
            _fileResult = File(zipStream, "application/zip", folder.Name + "-media.zip");
        }

        private void RenameDir(string path, string name)
        {
            try
            {
                path = GetRelativePath(path);
                var newPath = _fileSystem.Combine(Path.GetDirectoryName(path), name);
                _fileSystem.RenameFolder(path, newPath);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void MoveFile(string path, string newPath)
        {
            try
            {
                _fileSystem.RenameFile(GetRelativePath(path), GetRelativePath(newPath));
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void RenameFile(string path, string newName)
        {
            path = GetRelativePath(path);

            var fileType = Path.GetExtension(newName);
            if (!IsAllowedFileType(fileType))
            {
                throw new Exception(LangRes("E_FileExtensionForbidden"));
            }

            try
            {
                var folder = _fileSystem.GetFolderForFile(path);
                var newPath = _fileSystem.Combine(folder.Path, newName);

                _fileSystem.RenameFile(path, newPath);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void MoveDir(string path, string newPath)
        {
            try
            {
                newPath = _fileSystem.Combine(GetRelativePath(newPath), Path.GetFileName(path));
                _fileSystem.RenameFolder(GetRelativePath(path), newPath);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void CopyFile(string path, string newPath)
        {
            path = GetRelativePath(path);

            var file = _fileSystem.GetFile(path);
            if (!file.Exists)
            {
                throw new FileNotFoundException($"File {path} does not exist.", path);
            }

            try
            {
                newPath = _fileSystem.Combine(GetRelativePath(newPath), file.Name);

                if (_fileSystem.CheckUniqueFileName(newPath, out var uniquePath))
                {
                    newPath = uniquePath;
                }

                _fileSystem.CopyFile(path, newPath, false);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void DeleteFile(string path)
        {
            path = GetRelativePath(path);
            var file = _fileSystem.GetFile(path);
            if (!file.Exists)
            {
                throw new FileNotFoundException($"File {path} does not exist.", path);
            }

            try
            {
                _fileSystem.DeleteFile(path);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void DeleteDir(string path)
        {
            path = GetRelativePath(path);

            if (path == FileRoot)
            {
                throw new Exception(LangRes("E_CannotDeleteRoot"));
            }

            try
            {
                _fileSystem.DeleteFolder(path);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void CreateDir(string path, string name)
        {
            path = GetRelativePath(path);

            try
            {
                path = _fileSystem.Combine(path, name);
                _fileSystem.CreateFolder(path);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void CopyDir(string path, string targetPath)
        {
            path = GetRelativePath(path);
            targetPath = GetRelativePath(targetPath);

            try
            {
                _fileSystem.CopyFolder(path, targetPath, false);
                _output.Append(GetResultString());
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private async Task UploadAsync(string destinationPath, bool external = false)
        {
            destinationPath = GetRelativePath(destinationPath);

            string message = null;
            var hasError = false;

            try
            {
                // Copy uploaded files to file storage
                var files = Request.HasFormContentType ? Request.Form.Files : null;
                for (var i = 0; i < (files?.Count ?? 0); ++i)
                {
                    var uploadedFile = files[i];
                    var extension = Path.GetExtension(uploadedFile.FileName);

                    if (IsAllowedFileType(extension))
                    {
                        var path = _fileSystem.Combine(destinationPath, uploadedFile.FileName);
                        if (_fileSystem.CheckUniqueFileName(path, out var uniquePath))
                        {
                            path = uniquePath;
                        }

                        await _fileSystem.SaveStreamAsync(path, uploadedFile.OpenReadStream());
                    }
                    else
                    {
                        message = LangRes("E_UploadNotAll");
                    }
                }
            }
            catch (Exception ex)
            {
                hasError = true;
                message = ex.Message;
            }

            if (IsAjaxUpload())
            {
                if (external)
                {
                    var result = new
                    {
                        Success = !hasError,
                        Message = message
                    };
                    _contentType = "text/json";
                    _output.Append(JsonConvert.SerializeObject(result));
                }
                else
                {
                    if (message.HasValue())
                    {
                        _output.Append(GetResultString(message, hasError ? "error" : "ok"));
                    }
                }
            }
            else
            {
                _output.Append("<script>");
                _output.Append("parent.fileUploaded(" + GetResultString(message, hasError ? "error" : "ok") + ");");
                _output.Append("</script>");
            }
        }

        #endregion

        public async Task<IActionResult> ProcessRequest(string a = null, string d = null)
        {
            if (!Services.Permissions.Authorize(Permissions.Media.Upload))
            {
                return Content(T("Admin.AccessDenied.Description"), _contentType);
            }

            var action = Param("a") ?? a ?? "DIRLIST";

            try
            {
                if (a == null && Param("a") != null)
                {
                    action = Param("a");
                }

                switch (action.ToUpper())
                {
                    case "DIRLIST":
                        ListDirTree(Param("type"));
                        break;
                    case "FILESLIST":
                        ListFiles(Param("d"), Param("type"));
                        break;
                    case "COPYDIR":
                        CopyDir(Param("d"), Param("n"));
                        break;
                    case "COPYFILE":
                        CopyFile(Param("f"), Param("n"));
                        break;
                    case "CREATEDIR":
                        CreateDir(Param("d"), Param("n"));
                        break;
                    case "DELETEDIR":
                        DeleteDir(Param("d"));
                        break;
                    case "DELETEFILE":
                        DeleteFile(Param("f"));
                        break;
                    case "DOWNLOAD":
                        DownloadFile(Param("f"));
                        break;
                    case "DOWNLOADDIR":
                        DownloadDir(Param("d"));
                        break;
                    case "MOVEDIR":
                        MoveDir(Param("d"), Param("n"));
                        break;
                    case "MOVEFILE":
                        MoveFile(Param("f"), Param("n"));
                        break;
                    case "RENAMEDIR":
                        RenameDir(Param("d"), Param("n"));
                        break;
                    case "RENAMEFILE":
                        RenameFile(Param("f"), Param("n"));
                        break;
                    case "UPLOAD":
                        await UploadAsync(Param("d") ?? d, Param("ext").ToBool());
                        break;
                    default:
                        _output.Append(GetResultString("This action is not implemented.", "error"));
                        break;
                }
            }
            catch (Exception ex)
            {
                if (action == "UPLOAD")
                {
                    if (IsAjaxUpload())
                    {
                        _output.Append(GetResultString(LangRes("E_UploadNoFiles"), "error"));
                    }
                    else
                    {
                        _output.Append("<script>");
                        _output.Append("parent.fileUploaded(" + GetResultString(LangRes("E_UploadNoFiles"), "error") + ");");
                        _output.Append("</script>");
                    }
                }
                else
                {
                    _output.Append(GetResultString(ex.Message, "error"));
                }

                Logger.ErrorsAll(ex);
            }

            return _fileResult ?? Content(_output.ToString(), _contentType);
        }
    }
}