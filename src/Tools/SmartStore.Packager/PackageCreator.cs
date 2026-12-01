using System.Collections.Generic;
using System.IO;
using System.Linq;
using SmartStore.Core;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;
using SmartStore.Core.Packaging;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;

namespace SmartStore.Packager
{
    internal class PackageCreator
    {
        private readonly IVirtualPathProvider _vpp;
        private readonly IPackageBuilder _packageBuilder;
        private readonly string _rootPath;
        private readonly string _outputPath;

        public PackageCreator(string rootPath, string outputPath)
        {
            _rootPath = rootPath;
            _outputPath = outputPath;

            _vpp = new RootedVirtualPathProvider(rootPath);
            _packageBuilder = new PackageBuilder(new ApplicationEnvironment(_vpp, NullLogger.Instance));
        }

        /// <summary>
        /// Finds the plugins and themes below ~/Plugins and ~/Themes or, when neither exists, directly below the root.
        /// </summary>
        public static void ReadExtensions(IVirtualPathProvider vpp, IList<ExtensionInfo> plugins, IList<ExtensionInfo> themes)
        {
            IEnumerable<string> dirs = Enumerable.Empty<string>();

            if (vpp.DirectoryExists("~/Plugins") || vpp.DirectoryExists("~/Themes"))
            {
                if (vpp.DirectoryExists("~/Plugins"))
                {
                    dirs = dirs.Concat(vpp.ListDirectories("~/Plugins"));
                }
                if (vpp.DirectoryExists("~/Themes"))
                {
                    dirs = dirs.Concat(vpp.ListDirectories("~/Themes"));
                }
            }
            else
            {
                dirs = vpp.ListDirectories("~/");
            }

            foreach (var dir in dirs)
            {
                bool isTheme = false;

                // is it a plugin?
                var filePath = vpp.Combine(dir, "Description.txt");
                if (!vpp.FileExists(filePath))
                {
                    // ...no! is it a theme?
                    filePath = vpp.Combine(dir, "theme.config");
                    if (!vpp.FileExists(filePath))
                        continue;

                    isTheme = true;
                }

                try
                {
                    if (isTheme)
                    {
                        var manifest = ThemeManifest.Create(vpp.MapPath(dir));
                        themes.Add(new ExtensionInfo(dir, manifest.ThemeName));
                    }
                    else
                    {
                        var descriptor = PluginFileParser.ParsePluginDescriptionFile(vpp.MapPath(filePath));
                        if (descriptor != null)
                        {
                            plugins.Add(new ExtensionInfo(dir, descriptor.FolderName));
                        }
                    }
                }
                catch
                {
                    continue;
                }
            }
        }

        public FileInfo CreatePluginPackage(string path)
        {
            string virtualPath = _vpp.Combine(path, "Description.txt");

            if (!_vpp.FileExists(virtualPath))
            {
                return null;
            }

            var descriptor = PluginFileParser.ParsePluginDescriptionFile(_vpp.MapPath(virtualPath));

            if (descriptor != null)
            {
                return CreatePluginPackage(descriptor);
            }

            return null;
        }

        public FileInfo CreatePluginPackage(PluginDescriptor descriptor)
        {
            var result = new PackagingResult
            {
                ExtensionType = "Plugin",
                PackageName = descriptor.FolderName,
                PackageVersion = descriptor.Version.ToString(),
                PackageStream = _packageBuilder.BuildPackage(descriptor)
            };

            return SavePackageFile(result);
        }

        public FileInfo CreateThemePackage(string virtualPath)
        {
            //string virtualPath = "~/Themes/{0}".FormatInvariant(themeName);

            var manifest = ThemeManifest.Create(_vpp.MapPath(virtualPath));

            if (manifest != null)
            {
                return CreateThemePackage(manifest);
            }

            return null;
        }

        public FileInfo CreateThemePackage(ThemeManifest manifest)
        {
            var result = new PackagingResult
            {
                ExtensionType = "Theme",
                PackageName = manifest.ThemeName,
                PackageVersion = manifest.Version,
                PackageStream = _packageBuilder.BuildPackage(manifest)
            };

            return SavePackageFile(result);
        }

        private FileInfo SavePackageFile(PackagingResult result)
        {
            var fileName = string.Format("{0}{1}.{2}.nupkg",
                PackagingUtils.GetExtensionPrefix(result.ExtensionType),
                result.PackageName,
                result.PackageVersion);

            if (!Directory.Exists(_outputPath))
            {
                Directory.CreateDirectory(_outputPath);
            }

            fileName = Path.Combine(_outputPath, fileName);

            using (var stream = File.Create(fileName))
            {
                result.PackageStream.CopyTo(stream);
            }

            var fileInfo = new FileInfo(fileName);

            return fileInfo;
        }
    }
}
