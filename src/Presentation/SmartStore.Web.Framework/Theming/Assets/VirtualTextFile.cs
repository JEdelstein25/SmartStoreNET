using System;
using System.IO;
using System.Text;
using Microsoft.Extensions.FileProviders;

namespace SmartStore.Web.Framework.Theming.Assets
{
    /// <summary>
    /// A file whose content the app generates, such as the theme variables a stylesheet imports.
    /// </summary>
    public abstract class VirtualTextFile : IFileInfo
    {
        protected VirtualTextFile(string virtualPath)
        {
            Guard.NotEmpty(virtualPath, nameof(virtualPath));
            VirtualPath = virtualPath;
        }

        public string VirtualPath { get; }

        public bool Exists => true;
        public bool IsDirectory => false;
        public long Length => -1;
        public string PhysicalPath => null;
        public string Name => Path.GetFileName(VirtualPath);
        public DateTimeOffset LastModified => DateTimeOffset.UtcNow;

        protected abstract string GetContent();

        public Stream CreateReadStream()
        {
            return new MemoryStream(Encoding.UTF8.GetBytes(GetContent() ?? string.Empty), false);
        }
    }
}
