using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SmartStore.Core.IO;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;

namespace SmartStore.Core.Packaging
{
    public class PackageBuilder : IPackageBuilder
    {
        private readonly IApplicationEnvironment _env;

        public PackageBuilder(IApplicationEnvironment env)
        {
            this._env = env;
        }

        private static readonly string[] _ignoredThemeExtensions = new[] {
            "obj", "pdb", "exclude"
        };

        private static readonly string[] _ignoredThemePaths = new[] {
            "/obj/"
        };

        private static bool IgnoreFile(string filePath)
        {
            return String.IsNullOrEmpty(filePath) ||
                _ignoredThemePaths.Any(filePath.Contains) ||
                _ignoredThemeExtensions.Contains(Path.GetExtension(filePath).TrimStart('.'), StringComparer.OrdinalIgnoreCase);
        }


        public Stream BuildPackage(PluginDescriptor pluginDescriptor)
        {
            return BuildPackage(pluginDescriptor.ConvertToExtensionDescriptor());
        }

        public Stream BuildPackage(ThemeManifest themeManifest)
        {
            return BuildPackage(themeManifest.ConvertToExtensionDescriptor());
        }

        private Stream BuildPackage(ExtensionDescriptor extensionDescriptor)
        {
            var webRootFolder = _env.WebRootFolder;
            var folder = extensionDescriptor.ExtensionType.IsCaseInsensitiveEqual("theme") ? "Themes" : "Plugins";
            var sourcePath = folder + "/" + extensionDescriptor.Id + "/";
            var targetPath = "Content/" + folder + "/" + extensionDescriptor.Id + "/";

            var manifest = new PackageManifest
            {
                Id = PackagingUtils.BuildPackageId(extensionDescriptor.Id, extensionDescriptor.ExtensionType),
                Version = extensionDescriptor.Version.ToString(),
                Title = extensionDescriptor.Name ?? extensionDescriptor.Id,
                Description = extensionDescriptor.Description.NullEmpty() ?? "No Description"
            };
            manifest.Authors.Add(extensionDescriptor.Author ?? "Unknown");

            if (Uri.IsWellFormedUriString(extensionDescriptor.WebSite, UriKind.Absolute))
            {
                manifest.ProjectUrl = new Uri(extensionDescriptor.WebSite);
            }

            // ListFiles returns paths relative to the web root; strip the source path to get the path inside the extension folder.
            var files = webRootFolder.ListFiles(sourcePath, true)
                .Where(path => !IgnoreFile(path))
                .Select(path => new KeyValuePair<string, Func<Stream>>(
                    targetPath + path.Replace(sourcePath, ""),
                    () => webRootFolder.OpenFile(path)));

            var stream = new MemoryStream();
            PackageArchive.Write(stream, manifest, files);
            stream.Seek(0, SeekOrigin.Begin);

            return stream;
        }
    }
}
