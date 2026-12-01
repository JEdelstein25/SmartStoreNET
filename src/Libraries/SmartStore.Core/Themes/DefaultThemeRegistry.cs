using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Primitives;
using SmartStore.Collections;
using SmartStore.Core.Events;
using SmartStore.Core.IO;
using SmartStore.Core.Logging;
using SmartStore.Utilities;

namespace SmartStore.Core.Themes
{
    public partial class DefaultThemeRegistry : DisposableObject, IThemeRegistry
    {
        private readonly bool _enableMonitoring;
        private readonly string _themesBasePath;
        private readonly IEventPublisher _eventPublisher;
        private readonly IApplicationEnvironment _env;
        private readonly ConcurrentDictionary<string, ThemeManifest> _themes = new ConcurrentDictionary<string, ThemeManifest>(StringComparer.InvariantCultureIgnoreCase);
        private readonly object _monitorLock = new object();

        private readonly Regex _fileFilterPattern = new Regex(@"^\.(config|png|gif|jpg|jpeg|css|scss|js|cshtml|svg|json)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private IDisposable _monitor;
        private Dictionary<string, DateTime> _snapshot;

        public DefaultThemeRegistry(IEventPublisher eventPublisher, IApplicationEnvironment env, bool? enableMonitoring, string themesBasePath, bool autoLoadThemes)
        {
            _enableMonitoring = enableMonitoring ?? CommonHelper.GetAppSetting("sm:MonitorThemesFolder", true);
            _eventPublisher = eventPublisher;
            _env = env;
            _themesBasePath = themesBasePath.NullEmpty() ?? _env.ThemesFolder.RootPath;

            Logger = NullLogger.Instance;

            if (autoLoadThemes)
            {
                // load all themes initially
                ReloadThemes();
            }

            // start monitoring the themes folder
            this.StartMonitoring(false);
        }

        public ILogger Logger { get; set; }

        #region IThemeRegistry

        public bool ThemeManifestExists(string themeName)
        {
            if (themeName.IsEmpty())
                return false;

            ThemeManifest manifest;
            if (_themes.TryGetValue(themeName, out manifest))
            {
                return manifest.State == ThemeManifestState.Active;
            }

            return false;
        }

        public ThemeManifest GetThemeManifest(string themeName)
        {
            ThemeManifest value;
            if (themeName.HasValue() && _themes.TryGetValue(themeName, out value))
            {
                return value;
            }
            return null;
        }

        public ICollection<ThemeManifest> GetThemeManifests(bool includeHidden = false)
        {
            var allThemes = _themes.Values;

            if (includeHidden)
            {
                return allThemes.AsReadOnly();
            }
            else
            {
                return allThemes.Where(x => x.State == ThemeManifestState.Active).AsReadOnly();
            }
        }

        public void AddThemeManifest(ThemeManifest manifest)
        {
            AddThemeManifestInternal(manifest, false);
        }

        private void AddThemeManifestInternal(ThemeManifest manifest, bool isInit)
        {
            Guard.NotNull(manifest, nameof(manifest));

            if (!isInit)
            {
                TryRemoveManifest(manifest.ThemeName);
            }

            ThemeManifest baseManifest = null;
            if (manifest.BaseThemeName != null)
            {
                if (!_themes.TryGetValue(manifest.BaseThemeName, out baseManifest))
                {
                    manifest.State = ThemeManifestState.MissingBaseTheme;
                }
            }

            manifest.BaseTheme = baseManifest;
            var added = _themes.TryAdd(manifest.ThemeName, manifest);
            if (added && !isInit)
            {
                // post process
                var children = GetChildrenOf(manifest.ThemeName, false);
                foreach (var child in children)
                {
                    child.BaseTheme = manifest;
                    child.State = ThemeManifestState.Active;
                }
            }
        }

        [SuppressMessage("ReSharper", "AssignmentInConditionalExpression")]
        private bool TryRemoveManifest(string themeName)
        {
            bool result;
            ThemeManifest existing;
            if (result = _themes.TryRemove(themeName, out existing))
            {
                _eventPublisher.Publish(new ThemeTouchedEvent(themeName));

                existing.BaseTheme = null;

                // set all direct children as broken
                var children = GetChildrenOf(themeName, false);
                foreach (var child in children)
                {
                    child.BaseTheme = null;
                    child.State = ThemeManifestState.MissingBaseTheme;
                    _eventPublisher.Publish(new ThemeTouchedEvent(child.ThemeName));
                }
            }

            return result;
        }

        public bool IsChildThemeOf(string themeName, string baseTheme)
        {
            if (themeName.IsEmpty() && baseTheme.IsEmpty())
            {
                return false;
            }

            if (themeName.Equals(baseTheme, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var current = GetThemeManifest(themeName);
            if (current == null)
                return false;

            while (current.BaseThemeName != null)
            {
                if (baseTheme.Equals(current.BaseThemeName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (!_themes.TryGetValue(current.BaseThemeName, out current))
                {
                    return false;
                }
                //currentBaseName = current.BaseThemeName;
            }

            return false;
        }

        public IEnumerable<ThemeManifest> GetChildrenOf(string themeName, bool deep = true)
        {
            Guard.NotEmpty(themeName, nameof(themeName));

            if (!ThemeManifestExists(themeName))
                return Enumerable.Empty<ThemeManifest>();

            var derivedThemes = _themes.Values.Where(x => x.BaseThemeName != null && !x.ThemeName.IsCaseInsensitiveEqual(themeName));
            if (!deep)
            {
                derivedThemes = derivedThemes.Where(x => x.BaseThemeName.IsCaseInsensitiveEqual(themeName));
            }
            else
            {
                derivedThemes = derivedThemes.Where(x => IsChildThemeOf(x.ThemeName, themeName));
            }

            return derivedThemes;
        }

        public void ReloadThemes()
        {
            _themes.Clear();

            var folder = _env.ThemesFolder;
            var folderDatas = new List<ThemeFolderData>();
            var dirs = folder.ListDirectories("");

            // create folder (meta)datas first
            foreach (var path in dirs)
            {
                try
                {
                    var folderData = ThemeManifest.CreateThemeFolderData(folder.MapPath(path), _themesBasePath);
                    if (folderData != null)
                    {
                        folderDatas.Add(folderData);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Unable to create folder data for folder '{0}'".FormatCurrent(path));
                }
            }

            // perform topological sort (BaseThemes first...)
            IEnumerable<ThemeFolderData> sortedThemeFolders;
            try
            {
                sortedThemeFolders = folderDatas.ToArray().SortTopological(StringComparer.OrdinalIgnoreCase).Cast<ThemeFolderData>();
            }
            catch (CyclicDependencyException)
            {
                var ex = new CyclicDependencyException("Cyclic theme dependencies detected. Please check the 'baseTheme' attribute of your themes and ensure that they do not reference themselves (in)directly.");
                Logger.Error(ex);
                throw ex;
            }
            catch
            {
                throw;
            }

            // create theme manifests
            foreach (var themeFolder in sortedThemeFolders)
            {
                try
                {
                    var manifest = ThemeManifest.Create(themeFolder);
                    if (manifest != null)
                    {
                        AddThemeManifestInternal(manifest, true);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Unable to create manifest for theme '{0}'".FormatCurrent(themeFolder.FolderName));
                }
            }
        }

        #endregion

        #region Monitoring & Events

        public void StartMonitoring(bool force)
        {
            if (!(force || _enableMonitoring))
            {
                return;
            }

            lock (_monitorLock)
            {
                if (_monitor != null)
                {
                    return;
                }

                var vpp = _env.ThemesFolder.VirtualPathProvider;
                _snapshot = TakeSnapshot();
                _monitor = ChangeToken.OnChange(() => vpp.GetChangeToken(_themesBasePath), OnThemesFolderChanged);
            }
        }

        public void StopMonitoring()
        {
            lock (_monitorLock)
            {
                _monitor?.Dispose();
                _monitor = null;
                _snapshot = null;
            }
        }

        /// <summary>
        /// Gets all theme folders (key ends with "/") and all files below them (key "{Theme}/{path}"),
        /// each with its last write time.
        /// </summary>
        private Dictionary<string, DateTime> TakeSnapshot()
        {
            var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            var root = new DirectoryInfo(CommonHelper.MapPath(_themesBasePath));
            if (!root.Exists)
            {
                return result;
            }

            foreach (var themeDir in root.EnumerateDirectories())
            {
                try
                {
                    result[themeDir.Name + "/"] = themeDir.LastWriteTimeUtc;

                    foreach (var file in themeDir.EnumerateFiles("*", SearchOption.AllDirectories))
                    {
                        if (_fileFilterPattern.IsMatch(file.Extension))
                        {
                            result[Path.GetRelativePath(root.FullName, file.FullName).Replace('\\', '/')] = file.LastWriteTimeUtc;
                        }
                    }
                }
                catch (IOException)
                {
                    // The folder changed while we enumerated it: the next change notification catches up.
                }
            }

            return result;
        }

        /// <summary>
        /// The change token only says that something below the themes folder changed. Compare the folder with
        /// the previous snapshot to find out what changed, and raise the same events as before.
        /// </summary>
        private void OnThemesFolderChanged()
        {
            lock (_monitorLock)
            {
                if (_monitor == null || _snapshot == null)
                {
                    return;
                }

                var previous = _snapshot;
                var current = TakeSnapshot();
                _snapshot = current;

                var rootPath = CommonHelper.MapPath(_themesBasePath);
                string FullPath(string key) => Path.Combine(rootPath, key.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));

                var deletedFolders = previous.Keys.Where(x => x.EndsWith("/") && !current.ContainsKey(x)).ToList();
                var createdFolders = current.Keys.Where(x => x.EndsWith("/") && !previous.ContainsKey(x)).ToList();

                if (deletedFolders.Count == 1 && createdFolders.Count == 1)
                {
                    // One theme folder disappeared while another one appeared: the folder was renamed.
                    var oldName = deletedFolders[0].TrimEnd('/');
                    var newName = createdFolders[0].TrimEnd('/');
                    OnThemeFolderRenamed(newName, FullPath(newName), oldName, FullPath(oldName));
                }
                else
                {
                    foreach (var folder in deletedFolders)
                    {
                        var name = folder.TrimEnd('/');
                        OnThemeFolderDeleted(name, FullPath(name));
                    }
                }

                foreach (var key in previous.Keys.Where(x => !x.EndsWith("/") && !current.ContainsKey(x)))
                {
                    OnThemeFileChanged(key, FullPath(key), ThemeFileChangeType.Deleted);
                }

                foreach (var entry in current.Where(x => !x.Key.EndsWith("/")))
                {
                    if (!previous.TryGetValue(entry.Key, out var lastWrite))
                    {
                        OnThemeFileChanged(entry.Key, FullPath(entry.Key), ThemeFileChangeType.Created);
                    }
                    else if (lastWrite != entry.Value)
                    {
                        OnThemeFileChanged(entry.Key, FullPath(entry.Key), ThemeFileChangeType.Modified);
                    }
                }
            }
        }

        private void OnThemeFileChanged(string name, string fullPath, ThemeFileChangeType changeType)
        {
            // name is relative to the themes folder, e.g. "Flex/Views/Shared/_Layout.cshtml"
            var idx = name.IndexOf('/');
            if (idx < 0)
            {
                // must be a subfolder of "~/Themes/"
                return;
            }

            var themeName = name.Substring(0, idx);
            var relativePath = name.Substring(themeName.Length + 1);
            var isConfigFile = relativePath.IsCaseInsensitiveEqual("theme.config");

            if (changeType == ThemeFileChangeType.Modified && !isConfigFile)
            {
                // Monitor changes only for root theme.config
                return;
            }

            BaseThemeChangedEventArgs baseThemeChangedArgs = null;

            if (isConfigFile)
            {
                // config file changes always result in refreshing the corresponding theme manifest
                var di = new DirectoryInfo(Path.GetDirectoryName(fullPath));

                string oldBaseThemeName = null;
                var oldManifest = this.GetThemeManifest(di.Name);
                if (oldManifest != null)
                {
                    oldBaseThemeName = oldManifest.BaseThemeName;
                }

                try
                {
                    // Some text editors lock the file while they save it.
                    // Let's wait max. 250ms till the lock is gone (hopefully).
                    var fi = new FileInfo(fullPath);
                    fi.WaitForUnlock(250);

                    var newManifest = ThemeManifest.Create(di.FullName, _themesBasePath);
                    if (newManifest != null)
                    {
                        this.AddThemeManifestInternal(newManifest, false);

                        if (!oldBaseThemeName.IsCaseInsensitiveEqual(newManifest.BaseThemeName))
                        {
                            baseThemeChangedArgs = new BaseThemeChangedEventArgs
                            {
                                ThemeName = newManifest.ThemeName,
                                BaseTheme = newManifest.BaseTheme != null ? newManifest.BaseTheme.ThemeName : null,
                                OldBaseTheme = oldBaseThemeName
                            };
                        }

                        Logger.Debug("Changed theme manifest for '{0}'".FormatCurrent(name));
                    }
                    else
                    {
                        // something went wrong (most probably no 'theme.config'): remove the manifest
                        TryRemoveManifest(di.Name);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Could not touch theme manifest '{0}': {1}".FormatCurrent(name, ex.Message));
                    TryRemoveManifest(di.Name);
                }
            }

            if (baseThemeChangedArgs != null)
            {
                RaiseBaseThemeChanged(baseThemeChangedArgs);
            }

            RaiseThemeFileChanged(new ThemeFileChangedEventArgs
            {
                ChangeType = changeType,
                FullPath = fullPath,
                ThemeName = themeName,
                RelativePath = relativePath,
                IsConfigurationFile = isConfigFile
            });
        }

        private void OnThemeFolderRenamed(string name, string fullPath, string oldName, string oldFullPath)
        {
            TryRemoveManifest(oldName);

            try
            {
                var newManifest = GetThemeManifest(name);
                if (newManifest != null)
                {
                    this.AddThemeManifestInternal(newManifest, false);
                    Logger.Debug("Changed theme manifest for '{0}'".FormatCurrent(name));
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Could not touch theme manifest '{0}'".FormatCurrent(name));
            }

            RaiseThemeFolderRenamed(new ThemeFolderRenamedEventArgs
            {
                FullPath = fullPath,
                Name = name,
                OldFullPath = oldFullPath,
                OldName = oldName
            });
        }

        private void OnThemeFolderDeleted(string name, string fullPath)
        {
            TryRemoveManifest(name);

            RaiseThemeFolderDeleted(new ThemeFolderDeletedEventArgs
            {
                FullPath = fullPath,
                Name = name
            });
        }

        public event EventHandler<ThemeFileChangedEventArgs> ThemeFileChanged;
        protected void RaiseThemeFileChanged(ThemeFileChangedEventArgs e)
        {
            if (ThemeFileChanged != null)
                ThemeFileChanged(this, e);
        }

        public event EventHandler<ThemeFolderRenamedEventArgs> ThemeFolderRenamed;
        protected void RaiseThemeFolderRenamed(ThemeFolderRenamedEventArgs e)
        {
            if (ThemeFolderRenamed != null)
                ThemeFolderRenamed(this, e);
        }

        public event EventHandler<ThemeFolderDeletedEventArgs> ThemeFolderDeleted;
        protected void RaiseThemeFolderDeleted(ThemeFolderDeletedEventArgs e)
        {
            if (ThemeFolderDeleted != null)
                ThemeFolderDeleted(this, e);
        }

        public event EventHandler<BaseThemeChangedEventArgs> BaseThemeChanged;
        protected void RaiseBaseThemeChanged(BaseThemeChangedEventArgs e)
        {
            if (BaseThemeChanged != null)
                BaseThemeChanged(this, e);
        }

        #endregion

        #region Disposable

        protected override void OnDispose(bool disposing)
        {
            if (disposing)
            {
                StopMonitoring();
            }
        }

        #endregion
    }

}
