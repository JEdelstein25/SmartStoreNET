using System.Collections.Generic;

namespace SmartStore.Web.Framework.Theming.Assets
{
    public class CachedAssetEntry
    {
        public string Content { get; set; }
        public string OriginalVirtualPath { get; set; }
        public string PhysicalPath { get; set; }
        public IEnumerable<string> VirtualPathDependencies { get; set; }
        public string HashCode { get; set; }
        public string ThemeName { get; set; }
        public int StoreId { get; set; }
    }

    /// <summary>
    /// A file system based caching mechanism for dynamically translated assets like Sass.
    /// </summary>
    public interface IAssetCache
    {
        /// <param name="virtualPath">The stylesheet's path, such as "~/Themes/Flex/Content/theme.scss".</param>
        /// <param name="variablesHash">
        /// A hash of what the compile read besides files (theme variables, output style).
        /// An entry inserted with another hash is stale.
        /// </param>
        CachedAssetEntry GetAsset(string virtualPath, string variablesHash);

        CachedAssetEntry InsertAsset(string virtualPath, IEnumerable<string> virtualPathDependencies, string content, string variablesHash);

        bool InvalidateAsset(string virtualPath);

        void Clear();
    }
}
