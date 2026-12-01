using System;
using System.IO;

namespace SmartStore
{
    public static class FileSystemInfoExtensions
    {
        /// <summary>
        /// Determines whether this file system entry is a symbolic link.
        /// </summary>
        /// <param name="fsi">The directory or file in question.</param>
        /// <returns><code>true</code> if the entry is a symbolic link, <code>false</code> otherwise.</returns>
        public static bool IsSymbolicLink(this FileSystemInfo fsi)
        {
            return IsSymbolicLink(fsi, out _);
        }

        /// <summary>
        /// Determines whether this file system entry is a symbolic link.
        /// </summary>
        /// <param name="fsi">The directory or file in question.</param>
        /// <param name="finalPathName">The final target path name if the entry is a symbolic link or <c>null</c> otherwise</param>
        /// <returns><code>true</code> if the entry is a symbolic link, <code>false</code> otherwise.</returns>
        public static bool IsSymbolicLink(this FileSystemInfo fsi, out string finalPathName)
        {
            Guard.NotNull(fsi, nameof(fsi));

            finalPathName = null;

            // FileSystemInfo.Exists has some problems with symbolic links
            var exists = (fsi is DirectoryInfo)
                ? Directory.Exists(fsi.FullName)
                : File.Exists(fsi.FullName);

            if (!exists || fsi.LinkTarget == null)
                return false;

            var target = GetFinalPathName(fsi);
            if (string.Equals(Path.TrimEndingDirectorySeparator(target), Path.TrimEndingDirectorySeparator(fsi.FullName), StringComparison.OrdinalIgnoreCase))
                return false;

            finalPathName = target;
            return true;
        }

        /// <summary>
        /// Returns the full path to the target of a symbolic link or mount.
        /// </summary>
        /// <param name="fsi">The symbolic link in question.</param>
        /// <returns>The path to the target.</returns>
        public static string GetFinalPathName(this FileSystemInfo fsi)
        {
            Guard.NotNull(fsi, nameof(fsi));

            return fsi.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? fsi.FullName;
        }
    }
}
