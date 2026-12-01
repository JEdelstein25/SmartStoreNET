using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using Microsoft.Extensions.Primitives;
using SmartStore.Core.Logging;
using SmartStore.Utilities;

namespace SmartStore.Core.IO
{
    /// <summary>
    /// Resolves application relative virtual paths (e.g. ~/Themes/Flex/theme.config) through an <see cref="IFileProvider"/>
    /// rooted at the application content root.
    /// </summary>
    public class DefaultVirtualPathProvider : IVirtualPathProvider
    {
        private readonly ILogger _logger;
        private readonly IFileProvider _fileProvider;

        /// <param name="fileProvider">
        /// The provider that serves the files below "~/". Defaults to a <see cref="PhysicalFileProvider"/>
        /// over <see cref="CommonHelper.ContentRootPath"/> that excludes no files.
        /// </param>
        public DefaultVirtualPathProvider(ILogger logger, IFileProvider fileProvider = null)
        {
            _logger = logger;
            _fileProvider = fileProvider ?? new PhysicalFileProvider(CommonHelper.ContentRootPath, ExclusionFilters.None);
        }

        public IFileProvider FileProvider => _fileProvider;

        public virtual string Combine(params string[] paths)
        {
            return Path.Combine(paths).Replace(Path.DirectorySeparatorChar, '/');
        }

        public virtual bool DirectoryExists(string virtualPath)
        {
            return _fileProvider.GetDirectoryContents(ToSubpath(virtualPath)).Exists;
        }

        public virtual bool FileExists(string virtualPath)
        {
            var file = _fileProvider.GetFileInfo(ToSubpath(virtualPath));
            return file.Exists && !file.IsDirectory;
        }

        public virtual IChangeToken GetChangeToken(string virtualPath, IEnumerable<string> dependencies)
        {
            var tokens = (dependencies ?? new[] { virtualPath })
                .Select(x =>
                {
                    var subpath = ToSubpath(x);
                    var filter = _fileProvider.GetDirectoryContents(subpath).Exists
                        ? subpath.TrimEnd('/') + "/**/*"
                        : subpath;

                    return _fileProvider.Watch(filter);
                })
                .ToList();

            return tokens.Count == 1 ? tokens[0] : new CompositeChangeToken(tokens);
        }

        public virtual string GetFileHash(string virtualPath, IEnumerable<string> dependencies)
        {
            var sb = new StringBuilder();

            foreach (var dependency in dependencies ?? new[] { virtualPath })
            {
                var subpath = ToSubpath(dependency);
                sb.Append(subpath).Append('|');

                var contents = _fileProvider.GetDirectoryContents(subpath);
                var entries = contents.Exists
                    ? contents.OrderBy(x => x.Name, StringComparer.Ordinal)
                    : Enumerable.Repeat(_fileProvider.GetFileInfo(subpath), 1);

                foreach (var entry in entries.Where(x => x.Exists))
                {
                    sb.Append(entry.Name)
                        .Append('|').Append(entry.LastModified.UtcTicks)
                        .Append('|').Append(entry.IsDirectory ? -1 : entry.Length)
                        .Append(';');
                }
            }

            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                return BitConverter.ToString(hash, 0, 8).Replace("-", string.Empty);
            }
        }

        public virtual IEnumerable<string> ListDirectories(string virtualPath)
        {
            var root = GetAppRelativeDirectory(virtualPath);

            return _fileProvider
                .GetDirectoryContents(ToSubpath(virtualPath))
                .Where(x => x.IsDirectory)
                .Select(x => root + x.Name + "/");
        }

        public virtual IEnumerable<string> ListFiles(string virtualPath)
        {
            var root = GetAppRelativeDirectory(virtualPath);

            return _fileProvider
                .GetDirectoryContents(ToSubpath(virtualPath))
                .Where(x => !x.IsDirectory)
                .Select(x => root + x.Name);
        }

        public virtual string MapPath(string virtualPath)
        {
            return CommonHelper.MapPath(virtualPath);
        }

        public virtual string Normalize(string virtualPath)
        {
            var appRelativePath = ToAppRelative(virtualPath);
            if (appRelativePath == null)
            {
                throw new ArgumentException("Path '{0}' is not a valid application relative path.".FormatCurrent(virtualPath), nameof(virtualPath));
            }

            return appRelativePath.Substring(1);
        }

        public virtual Stream OpenFile(string virtualPath)
        {
            return _fileProvider.GetFileInfo(ToSubpath(virtualPath)).CreateReadStream();
        }

        /// <summary>
        /// Converts a virtual path to an application relative path (starting with "~/") and resolves "." and ".." segments.
        /// Returns <c>null</c> when the path is relative or points outside of the application root.
        /// </summary>
        public virtual string ToAppRelative(string virtualPath)
        {
            if (IsMalformedVirtualPath(virtualPath))
                return null;

            var path = virtualPath.Replace(Path.DirectorySeparatorChar, '/');

            if (path == "~")
            {
                return "~/";
            }
            else if (path.StartsWith("~/"))
            {
                path = path.Substring(2);
            }
            else if (path.StartsWith("/"))
            {
                path = path.Substring(1);
            }
            else
            {
                _logger.Info("Path '{0}' cannot be made app relative: Path is not rooted.".FormatCurrent(virtualPath));
                return null;
            }

            var segments = new List<string>();
            foreach (var segment in path.Split('/'))
            {
                if (segment == ".")
                {
                    continue;
                }

                if (segment == "..")
                {
                    if (segments.Count == 0)
                    {
                        _logger.Info("Path '{0}' cannot be made app relative: Path is outside of the application root.".FormatCurrent(virtualPath));
                        return null;
                    }

                    segments.RemoveAt(segments.Count - 1);
                    continue;
                }

                segments.Add(segment);
            }

            return "~/" + string.Join("/", segments);
        }

        /// <summary>
        /// We want to reject path that contains ".." going outside of the application root.
        /// ToAppRelative does that already, but we want to do the same while avoiding exceptions.
        /// 
        /// Note: This method doesn't detect all cases of malformed paths, it merely checks
        ///       for *some* cases of malformed paths, so this is not a replacement for full virtual path
        ///       verification through <see cref="ToAppRelative(string)"/>.
        ///       In other words, !IsMalformed does *not* imply "IsWellformed".
        /// </summary>
        public bool IsMalformedVirtualPath(string virtualPath)
        {
            if (string.IsNullOrEmpty(virtualPath))
                return true;

            if (virtualPath.IndexOf("..", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                virtualPath = virtualPath.Replace(Path.DirectorySeparatorChar, '/');
                string rootPrefix = virtualPath.StartsWith("~/") ? "~/" : virtualPath.StartsWith("/") ? "/" : "";
                if (!string.IsNullOrEmpty(rootPrefix))
                {
                    string[] terms = virtualPath.Substring(rootPrefix.Length).Split('/');
                    int depth = 0;
                    foreach (var term in terms)
                    {
                        if (term == "..")
                        {
                            if (depth == 0)
                            {
                                _logger.Info("Path '{0}' cannot be made app relative: Too many '..'".FormatCurrent(virtualPath));
                                return true;
                            }
                            depth--;
                        }
                        else
                        {
                            depth++;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Converts a virtual path ("~/Themes/Flex" or "/Themes/Flex") to a path relative to the file provider root ("Themes/Flex").
        /// </summary>
        protected virtual string ToSubpath(string virtualPath)
        {
            Guard.NotNull(virtualPath, nameof(virtualPath));

            return virtualPath.Replace(Path.DirectorySeparatorChar, '/').TrimStart('~').TrimStart('/');
        }

        private string GetAppRelativeDirectory(string virtualPath)
        {
            return "~/" + ToSubpath(virtualPath).TrimEnd('/').EnsureEndsWith("/").TrimStart('/');
        }
    }
}
