using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SmartStore.Core.Data;
using SmartStore.Core.Plugins;

namespace SmartStore.Web.Framework.Theming.Assets
{
    public sealed class ModuleImport
    {
        public string VirtualPath { get; internal set; }
        public string PhysicalPath { get; internal set; }
        public PluginDescriptor PluginDescriptor { get; internal set; }
        public bool IsAdmin { get; internal set; }

        public override string ToString()
        {
            return VirtualPath;
        }

        public override int GetHashCode()
        {
            return VirtualPath.GetHashCode();
        }

        public override bool Equals(object obj)
        {
            if (!(obj is ModuleImport other))
                return false;

            return string.Equals(this.VirtualPath, other.VirtualPath, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// The virtual "~/.app/moduleimports.scss" import: imports the public.scss (or admin.scss)
    /// in the Content folder of each installed plugin.
    /// </summary>
    public class ModuleImportsVirtualFile : VirtualTextFile
    {
        private static readonly Lazy<(HashSet<ModuleImport> Public, HashSet<ModuleImport> Admin)> _imports
            = new Lazy<(HashSet<ModuleImport>, HashSet<ModuleImport>)>(CollectModuleImports);

        private static (HashSet<ModuleImport>, HashSet<ModuleImport>) CollectModuleImports()
        {
            var publicImports = new HashSet<ModuleImport>();
            var adminImports = new HashSet<ModuleImport>();

            if (!DataSettings.DatabaseIsInstalled())
            {
                return (publicImports, adminImports);
            }

            var installedPlugins = PluginManager.ReferencedPlugins.Where(x => x.Installed);
            var root = PluginManager.PluginsLocation;

            foreach (var plugin in installedPlugins)
            {
                var contentDir = Path.Combine(plugin.PhysicalPath, "Content");
                if (!Directory.Exists(contentDir))
                    continue;

                TryAddImport(plugin, publicImports, "public.scss");
                TryAddImport(plugin, adminImports, "admin.scss");
            }

            return (publicImports, adminImports);

            void TryAddImport(PluginDescriptor plugin, HashSet<ModuleImport> imports, string name)
            {
                var physicalPath = Path.Combine(plugin.PhysicalPath, "Content", name);
                if (File.Exists(physicalPath))
                {
                    imports.Add(new ModuleImport
                    {
                        PhysicalPath = physicalPath,
                        VirtualPath = $"{root}/{plugin.FolderName}/Content/{name}",
                        PluginDescriptor = plugin,
                        IsAdmin = name.Contains("admin")
                    });
                }
            }
        }

        public static ModuleImport[] PublicImports => _imports.Value.Public.ToArray();

        public static ModuleImport[] AdminImports => _imports.Value.Admin.ToArray();

        public ModuleImportsVirtualFile(string virtualPath, bool isAdmin)
            : base(virtualPath)
        {
            IsAdmin = isAdmin;
        }

        public bool IsAdmin { get; }

        protected override string GetContent()
        {
            var sb = new StringBuilder();

            foreach (var imp in IsAdmin ? AdminImports : PublicImports)
            {
                sb.AppendLine($"@import '{imp.VirtualPath}';");
            }

            return sb.ToString();
        }
    }
}
