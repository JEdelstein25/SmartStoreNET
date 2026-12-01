using System.IO;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;

namespace SmartStore.Packager
{
    /// <summary>
    /// Resolves "~/" against an arbitrary root folder (e.g. build/Web) instead of the application content root.
    /// </summary>
    public class RootedVirtualPathProvider : DefaultVirtualPathProvider
    {
        private readonly string _rootPath;

        public RootedVirtualPathProvider(string rootPath)
            : base(NullLogger.Instance, new PhysicalFileProvider(Path.GetFullPath(rootPath), ExclusionFilters.None))
        {
            _rootPath = Path.GetFullPath(rootPath);
        }

        public override string MapPath(string virtualPath)
        {
            var relativePath = ToSubpath(virtualPath).Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(_rootPath, relativePath);
        }
    }
}
