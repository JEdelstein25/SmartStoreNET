using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using SmartStore.Core.IO;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;
using Log = SmartStore.Core.Logging;

namespace SmartStore.Core.Packaging
{
    public class PackageInstaller : IPackageInstaller
    {
        private readonly IVirtualPathProvider _virtualPathProvider;
        private readonly IPluginFinder _pluginFinder;
        private readonly IThemeRegistry _themeRegistry;
        private readonly IFolderUpdater _folderUpdater;
        private readonly INotifier _notifier;
        private readonly Log.ILogger _logger;

        public PackageInstaller(
            IVirtualPathProvider virtualPathProvider,
            IPluginFinder pluginFinder,
            IThemeRegistry themeRegistry,
            IFolderUpdater folderUpdater,
            INotifier notifier,
            Log.ILogger logger)
        {
            _virtualPathProvider = virtualPathProvider;
            _pluginFinder = pluginFinder;
            _themeRegistry = themeRegistry;
            _folderUpdater = folderUpdater;
            _notifier = notifier;
            _logger = logger;
        }

        public Localizer T { get; set; }

        public PackageInfo Install(Stream packageStream, string location, string applicationPath)
        {
            Guard.NotNull(packageStream, nameof(packageStream));

            PackageArchive package;
            try
            {
                package = PackageArchive.Open(packageStream, leaveOpen: true);
            }
            catch (Exception ex)
            {
                throw new SmartException(T("Admin.Packaging.StreamError"), ex);
            }

            using (package)
            {
                return InstallPackage(package, applicationPath);
            }
        }

        /// <summary>
        /// Tries to install the package
        /// </summary>
        /// <param name="package">The package to install</param>
        /// <param name="applicationPath">The physical app root path</param>
        /// <returns>An instance of <see cref="PackageInfo"/> type</returns>
        private PackageInfo InstallPackage(PackageArchive package, string applicationPath)
        {
            bool previousInstalled;

            // 1. See if extension was previous installed and backup its folder if so
            try
            {
                previousInstalled = BackupExtensionFolder(package.ExtensionFolder(), package.ExtensionId());
            }
            catch (Exception exception)
            {
                throw new SmartException(T("Admin.Packaging.BackupError"), exception);
            }

            if (previousInstalled)
            {
                // 2. If extension is installed, need to un-install first
                try
                {
                    UninstallExtensionIfNeeded(package);
                }
                catch (Exception exception)
                {
                    throw new SmartException(T("Admin.Packaging.UninstallError"), exception);
                }
            }

            var packageInfo = ExecuteInstall(package, applicationPath);

            // check if the new package is compatible with current SmartStore version
            var descriptor = package.GetExtensionDescriptor(packageInfo.Type, applicationPath);

            if (descriptor != null)
            {
                packageInfo.ExtensionDescriptor = descriptor;

                if (!PluginManager.IsAssumedCompatible(descriptor.MinAppVersion))
                {
                    if (previousInstalled)
                    {
                        // restore the previous version
                        RestoreExtensionFolder(package.ExtensionFolder(), package.ExtensionId());
                    }
                    else
                    {
                        // just uninstall the new package
                        Uninstall(package.Id, _virtualPathProvider.MapPath("~\\"));
                    }

                    var msg = T("Admin.Packaging.IsIncompatible", SmartStoreVersion.CurrentFullVersion);
                    _logger.Error(msg);
                    throw new SmartException(msg);
                }
            }

            return packageInfo;
        }

        /// <summary>
        /// Copies the package content into the application.
        /// </summary>
        /// <param name="package">The package to install.</param>
        /// <param name="targetPath">The path where to install the package.</param>
        /// <returns>The package information.</returns>
        private PackageInfo ExecuteInstall(PackageArchive package, string targetPath)
        {
            var skippedFiles = package.ExtractContent(targetPath);
            foreach (var skipped in skippedFiles)
            {
                _logger.Warn("Skipped package file '{0}': transform files are not supported.".FormatInvariant(skipped));
            }

            return new PackageInfo
            {
                SkippedFiles = skippedFiles,
                Id = package.Id,
                Name = package.Title ?? package.Id,
                Version = package.Version,
                Type = package.IsTheme() ? "Theme" : "Plugin",
                Path = targetPath
            };
        }

        public void Uninstall(string packageId, string applicationFolder)
        {
            string extensionFullPath = string.Empty;

            if (packageId.StartsWith(PackagingUtils.GetExtensionPrefix("Theme")))
            {
                extensionFullPath = _virtualPathProvider.MapPath("~/Themes/" + packageId.Substring(PackagingUtils.GetExtensionPrefix("Theme").Length));
            }
            else if (packageId.StartsWith(PackagingUtils.GetExtensionPrefix("Plugin")))
            {
                extensionFullPath = _virtualPathProvider.MapPath("~/Plugins/" + packageId.Substring(PackagingUtils.GetExtensionPrefix("Plugin").Length));
            }

            if (string.IsNullOrEmpty(extensionFullPath) || !System.IO.Directory.Exists(extensionFullPath))
            {
                throw new SmartException(T("Admin.Packaging.NotFound", packageId));
            }

            // If the package was not installed through nuget we still need to try to uninstall it by removing its directory
            if (Directory.Exists(extensionFullPath))
            {
                Directory.Delete(extensionFullPath, true);
            }
        }

        [SuppressMessage("ReSharper", "UnusedMethodReturnValue.Local")]
        private bool RestoreExtensionFolder(string extensionFolder, string extensionId)
        {
            var virtualSource = _virtualPathProvider.Combine("~", extensionFolder, extensionId);
            var source = new DirectoryInfo(_virtualPathProvider.MapPath(virtualSource));

            if (source.Exists)
            {
                var tempPath = _virtualPathProvider.Combine("~/App_Data", "_Backup", extensionFolder, extensionId);
                string localTempPath = null;
                for (int i = 0; i < 1000; i++)
                {
                    localTempPath = _virtualPathProvider.MapPath(tempPath) + (i == 0 ? "" : "." + i.ToString());
                    if (!System.IO.Directory.Exists(localTempPath))
                    {
                        System.IO.Directory.CreateDirectory(localTempPath);
                        break;
                    }
                    localTempPath = null;
                }

                if (localTempPath == null)
                {
                    throw new SmartException(T("Admin.Packaging.TooManyBackups", tempPath));
                }

                var backupFolder = new DirectoryInfo(localTempPath);
                _folderUpdater.Restore(backupFolder, source);
                _notifier.Information(T("Admin.Packaging.RestoreSuccess", virtualSource));

                return true;
            }

            return false;
        }

        private bool BackupExtensionFolder(string extensionFolder, string extensionId)
        {
            var source = new DirectoryInfo(_virtualPathProvider.MapPath(_virtualPathProvider.Combine("~", extensionFolder, extensionId)));

            if (source.Exists)
            {
                var tempPath = _virtualPathProvider.Combine("~/App_Data", "_Backup", extensionFolder, extensionId);
                string localTempPath = null;
                for (int i = 0; i < 1000; i++)
                {
                    localTempPath = _virtualPathProvider.MapPath(tempPath) + (i == 0 ? "" : "." + i.ToString());
                    if (!System.IO.Directory.Exists(localTempPath))
                    {
                        System.IO.Directory.CreateDirectory(localTempPath);
                        break;
                    }
                    localTempPath = null;
                }

                if (localTempPath == null)
                {
                    throw new SmartException(T("Admin.Packaging.TooManyBackups", tempPath));
                }

                var backupFolder = new DirectoryInfo(localTempPath);
                _folderUpdater.Backup(source, backupFolder);
                _notifier.Information(T("Admin.Packaging.BackupSuccess", backupFolder.Name));

                return true;
            }

            return false;
        }

        private void UninstallExtensionIfNeeded(PackageArchive package)
        {
            // Remove the installed extension so files the new version no longer ships do not linger.
            try
            {
                Uninstall(package.Id, _virtualPathProvider.MapPath("~\\"));
                //_notifier.Information("Successfully un-installed local package {0}".FormatInvariant(package.ExtensionId()));
            }
            catch { }
        }
    }

}
