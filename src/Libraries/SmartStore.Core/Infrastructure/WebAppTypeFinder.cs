using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SmartStore.Core.Logging;
using SmartStore.Core.Plugins;
using SmartStore.Utilities;

namespace SmartStore.Core.Infrastructure
{
    /// <summary>
    /// Provides information about types in the current web application. 
    /// Optionally this class can look at all assemblies in the bin folder.
    /// </summary>
    public class WebAppTypeFinder : AppDomainTypeFinder
    {
        private readonly Lazy<IEnumerable<Assembly>> _allAssembliesResolver;
        private readonly Lazy<IEnumerable<Assembly>> _activeAssembliesResolver;

        public WebAppTypeFinder()
        {
            EnsureBinFolderAssembliesLoaded = CommonHelper.GetAppSetting<bool>("sm:EnableDynamicDiscovery", true);
            _allAssembliesResolver = new Lazy<IEnumerable<Assembly>>(() => this.GetAssembliesInternal(false));
            _activeAssembliesResolver = new Lazy<IEnumerable<Assembly>>(() => this.GetAssembliesInternal(true));
        }

        /// <summary>
        /// Gets or sets wether assemblies in the bin folder of the web application should be explicitly checked for being loaded on application load. 
        /// When <c>true</c>, the assemblies of all loaded plugins are included, also when no type of theirs has been used yet.
        /// </summary>
        public bool EnsureBinFolderAssembliesLoaded { get; set; }

        /// <summary>
        /// Gets a physical disk path of the directory that contains the application assemblies
        /// </summary>
        /// <returns>The physical path. E.g. "c:\inetpub\wwwroot\bin"</returns>
        public virtual string GetBinDirectory()
        {
            return AppContext.BaseDirectory;
        }

        public override IEnumerable<Assembly> GetAssemblies(bool ignoreInactivePlugins = false)
        {
            if (ignoreInactivePlugins)
            {
                return _activeAssembliesResolver.Value;
            }
            else
            {
                return _allAssembliesResolver.Value;
            }
        }

        private IEnumerable<Assembly> GetAssembliesInternal(bool ignoreInactivePlugins)
        {
            if (ignoreInactivePlugins)
            {
                var allAssemblies = _allAssembliesResolver.Value;
                return allAssemblies.Where(x => PluginManager.IsActivePluginAssembly(x)).AsReadOnly();
            }

            return base.GetAssemblies(false);
        }

        /// <summary>
        /// Adds the assemblies of all loaded plugins, including plugins that are not installed.
        /// </summary>
        protected override void AddCustomAssemblies(HashSet<string> addedAssemblyNames, HashSet<Assembly> assemblies)
        {
            base.AddCustomAssemblies(addedAssemblyNames, assemblies);

            if (!EnsureBinFolderAssembliesLoaded)
            {
                return;
            }

            foreach (var assembly in PluginManager.PluginAssemblies)
            {
                if (addedAssemblyNames.Add(assembly.FullName))
                {
                    assemblies.Add(assembly);
                    Logger.DebugFormat("Added plugin assembly '{0}'", assembly.FullName);
                }
            }
        }

        #region Obsolete

        ///// <summary>
        ///// Makes sure matching assemblies in the supplied folder are loaded into the app domain.
        ///// </summary>
        ///// <param name="path">The physical path to a directory containing dlls to load into the app domain.</param>
        //protected virtual void LoadCandidateAssembliesFromFolder(string path)
        //{
        //	var alreadyLoadedAssemblyNames = new HashSet<string>();
        //	var appDomainAssemblies = base.GetAssemblies();

        //	foreach (var a in appDomainAssemblies)
        //	{
        //		alreadyLoadedAssemblyNames.Add(a.FullName);
        //	}

        //	if (!Directory.Exists(path))
        //	{
        //		return;
        //	}

        //	var dlls = Directory.GetFiles(path, "*.dll");

        //	foreach (string dllPath in dlls)
        //	{
        //		try
        //		{
        //			var an = AssemblyName.GetAssemblyName(dllPath);
        //			if (!alreadyLoadedAssemblyNames.Contains(an.FullName) && Matches(an.FullName))
        //			{
        //				App.Load(an);
        //			}
        //		}
        //		catch (BadImageFormatException ex)
        //		{
        //			Trace.TraceError(ex.ToString());
        //		}
        //	}
        //}

        #endregion
    }
}
